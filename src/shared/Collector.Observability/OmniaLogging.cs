using System.Threading.Channels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Collector.Observability;

/// <summary>Une entrée de log en attente d'envoi vers Omnia.</summary>
public sealed record OmniaLogEntry(string Category, string Level, string Message, string? Exception, DateTime OccurredAtUtc);

/// <summary>
/// File bornée entre les loggers (appelés sur le chemin des requêtes, ne doivent jamais bloquer) et
/// l'envoi HTTP vers Omnia (en arrière-plan). Pleine, elle jette les nouvelles entrées et les compte :
/// un service en boucle d'erreurs ne doit ni saturer la mémoire ni noyer Omnia (incident du 2026-10-24).
/// </summary>
public sealed class OmniaLogBuffer
{
    private readonly Channel<OmniaLogEntry> _channel;
    private long _dropped;

    public OmniaLogBuffer(int capacity = 1000)
    {
        // Avec DropWrite, TryWrite renvoie true même quand l'entrée est jetée : le rappel itemDropped
        // est la seule façon fiable de les compter.
        _channel = Channel.CreateBounded<OmniaLogEntry>(
            new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.DropWrite,
                SingleReader = true,
            },
            _ => Interlocked.Increment(ref _dropped));
    }

    public ChannelReader<OmniaLogEntry> Reader => _channel.Reader;

    public void Enqueue(OmniaLogEntry entry) => _channel.Writer.TryWrite(entry);

    /// <summary>Renvoie le nombre d'entrées jetées depuis le dernier appel, puis le remet à zéro.</summary>
    public long TakeDroppedCount() => Interlocked.Exchange(ref _dropped, 0);
}

/// <summary>
/// Transfère vers Omnia les logs applicatifs (<see cref="ILogger"/>) à partir du niveau Warning.
/// Les exceptions non gérées passent déjà par <see cref="OmniaExceptionLogging"/> : la catégorie du
/// middleware d'exception est exclue pour ne pas les envoyer deux fois.
/// </summary>
public sealed class OmniaLoggerProvider : ILoggerProvider
{
    private static readonly string[] ExcludedCategoryPrefixes =
    [
        // Le HttpClient "omnia" journalise ses propres requêtes : les renvoyer à Omnia bouclerait.
        "System.Net.Http.HttpClient.omnia",
        "Collector.Observability",
        "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware",
    ];

    private readonly OmniaLogBuffer _queue;
    private readonly LogLevel _minLevel;

    public OmniaLoggerProvider(OmniaLogBuffer queue, LogLevel minLevel)
    {
        _queue = queue;
        _minLevel = minLevel;
    }

    public ILogger CreateLogger(string categoryName)
    {
        foreach (string prefix in ExcludedCategoryPrefixes)
        {
            if (categoryName.StartsWith(prefix, StringComparison.Ordinal)) return Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        }
        return new OmniaLogger(categoryName, _queue, _minLevel);
    }

    public void Dispose()
    {
    }

    private sealed class OmniaLogger(string category, OmniaLogBuffer queue, LogLevel minLevel) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= minLevel;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            string message = exception is null ? formatter(state, exception) : $"{formatter(state, exception)} — {ExceptionDetails.RootMessage(exception)}";
            queue.Enqueue(new OmniaLogEntry(category, ToOmniaLevel(logLevel), message, exception?.ToString(), DateTime.UtcNow));
        }

        private static string ToOmniaLevel(LogLevel level) => level switch
        {
            LogLevel.Critical => "critical",
            LogLevel.Error => "error",
            LogLevel.Warning => "warning",
            LogLevel.Information => "info",
            _ => "debug",
        };
    }
}

/// <summary>
/// Vide la file vers Omnia en arrière-plan, plafonné à <c>maxPerMinute</c> envois par minute. Au-delà,
/// les entrées sont jetées et un seul log de synthèse signale combien l'ont été.
/// </summary>
public sealed class OmniaLogForwarder : BackgroundService
{
    private readonly OmniaLogBuffer _queue;
    private readonly IOmniaClient _omnia;
    private readonly TimeProvider _time;
    private readonly int _maxPerMinute;
    private DateTimeOffset _windowStart;
    private int _sentInWindow;
    private long _rateLimitedInWindow;

    public OmniaLogForwarder(OmniaLogBuffer queue, IOmniaClient omnia, TimeProvider time, int maxPerMinute)
    {
        _queue = queue;
        _omnia = omnia;
        _time = time;
        _maxPerMinute = maxPerMinute;
        _windowStart = time.GetUtcNow();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (OmniaLogEntry entry in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                await ForwardAsync(entry, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Arrêt normal du service.
        }
    }

    internal async Task ForwardAsync(OmniaLogEntry entry, CancellationToken ct)
    {
        DateTimeOffset now = _time.GetUtcNow();
        if (now - _windowStart >= TimeSpan.FromMinutes(1))
        {
            await ReportDroppedAsync(ct);
            _windowStart = now;
            _sentInWindow = 0;
        }

        if (_sentInWindow >= _maxPerMinute)
        {
            _rateLimitedInWindow++;
            return;
        }

        _sentInWindow++;
        await _omnia.SendLogAsync(entry.Category, entry.Level, entry.Message, new
        {
            service = _omnia.ServiceName,
            occurredAtUtc = entry.OccurredAtUtc,
            exception = entry.Exception,
        }, ct);
    }

    private async Task ReportDroppedAsync(CancellationToken ct)
    {
        long dropped = _rateLimitedInWindow + _queue.TakeDroppedCount();
        _rateLimitedInWindow = 0;
        if (dropped == 0) return;
        await _omnia.SendLogAsync("LogForwarding", "warning",
            $"{dropped} log(s) non transmis à Omnia sur la dernière minute (plafond {_maxPerMinute}/min ou file pleine).",
            new { service = _omnia.ServiceName, dropped }, ct);
    }
}

public static class OmniaLoggingExtensions
{
    /// <summary>
    /// Branche les logs <see cref="ILogger"/> du service sur Omnia. Réglages : <c>Omnia:LogMinLevel</c>
    /// (défaut Warning) et <c>Omnia:MaxLogsPerMinute</c> (défaut 60). Requiert un <see cref="IOmniaClient"/>
    /// enregistré ; sans configuration Omnia, le client ignore les envois.
    /// </summary>
    public static IHostApplicationBuilder AddOmniaLogging(this IHostApplicationBuilder builder)
    {
        IConfiguration configuration = builder.Configuration;
        LogLevel minLevel = Enum.TryParse(configuration["Omnia:LogMinLevel"], ignoreCase: true, out LogLevel parsed) ? parsed : LogLevel.Warning;
        int maxPerMinute = int.TryParse(configuration["Omnia:MaxLogsPerMinute"], out int max) && max > 0 ? max : 60;

        OmniaLogBuffer queue = new();
        builder.Services.AddSingleton(queue);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddHostedService(sp => new OmniaLogForwarder(
            queue, sp.GetRequiredService<IOmniaClient>(), sp.GetRequiredService<TimeProvider>(), maxPerMinute));
        builder.Logging.AddProvider(new OmniaLoggerProvider(queue, minLevel));
        return builder;
    }
}
