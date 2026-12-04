using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Xunit;

namespace Collector.Observability.Tests;

[Trait("Category", "Unit")]
public sealed class OmniaLoggingTests
{
    private static List<OmniaLogEntry> Drain(OmniaLogBuffer queue)
    {
        List<OmniaLogEntry> entries = [];
        while (queue.Reader.TryRead(out OmniaLogEntry? entry)) entries.Add(entry);
        return entries;
    }

    [Fact]
    public void Logger_transmet_a_partir_du_niveau_minimum()
    {
        OmniaLogBuffer queue = new();
        ILogger logger = new OmniaLoggerProvider(queue, LogLevel.Warning).CreateLogger("Catalog.Api.Orders");

        logger.LogInformation("ignoré");
        logger.LogWarning("stock incohérent pour {ArticleId}", 42);
        logger.LogError(new InvalidOperationException("racine"), "échec de paiement");

        List<OmniaLogEntry> entries = Drain(queue);
        Assert.Equal(2, entries.Count);
        Assert.Equal("warning", entries[0].Level);
        Assert.Equal("stock incohérent pour 42", entries[0].Message);
        Assert.Equal("Catalog.Api.Orders", entries[0].Category);
        Assert.Equal("error", entries[1].Level);
        Assert.Contains("racine", entries[1].Message);
        Assert.Contains("InvalidOperationException", entries[1].Exception);
    }

    [Theory]
    [InlineData("System.Net.Http.HttpClient.omnia.LogicalHandler")]
    [InlineData("Collector.Observability.OmniaLogForwarder")]
    [InlineData("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware")]
    public void Logger_ignore_les_categories_qui_boucleraient_ou_doublonneraient(string category)
    {
        OmniaLogBuffer queue = new();
        ILogger logger = new OmniaLoggerProvider(queue, LogLevel.Warning).CreateLogger(category);

        logger.LogError("ne doit pas partir");

        Assert.Empty(Drain(queue));
    }

    [Fact]
    public void File_pleine_jette_et_compte_les_entrees()
    {
        OmniaLogBuffer queue = new(capacity: 2);
        for (int i = 0; i < 5; i++)
        {
            queue.Enqueue(new OmniaLogEntry("c", "warning", $"m{i}", null, DateTime.UtcNow));
        }

        Assert.Equal(2, Drain(queue).Count);
        Assert.Equal(3, queue.TakeDroppedCount());
        Assert.Equal(0, queue.TakeDroppedCount());
    }

    [Fact]
    public async Task Forwarder_plafonne_par_minute_puis_signale_les_logs_jetes()
    {
        OmniaLogBuffer queue = new();
        Mock<IOmniaClient> omnia = new();
        omnia.SetupGet(o => o.ServiceName).Returns("Catalog");
        FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero));
        OmniaLogForwarder forwarder = new(queue, omnia.Object, time, maxPerMinute: 2);
        OmniaLogEntry entry = new("Catalog.Api", "warning", "m", null, DateTime.UtcNow);

        for (int i = 0; i < 5; i++) await forwarder.ForwardAsync(entry, CancellationToken.None);

        omnia.Verify(o => o.SendLogAsync("Catalog.Api", "warning", "m", It.IsAny<object?>(), It.IsAny<CancellationToken>()), Times.Exactly(2));

        time.Advance(TimeSpan.FromMinutes(1));
        await forwarder.ForwardAsync(entry, CancellationToken.None);

        omnia.Verify(o => o.SendLogAsync("LogForwarding", "warning",
            It.Is<string>(m => m.StartsWith("3 log(s)", StringComparison.Ordinal)), It.IsAny<object?>(), It.IsAny<CancellationToken>()), Times.Once);
        omnia.Verify(o => o.SendLogAsync("Catalog.Api", "warning", "m", It.IsAny<object?>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }
}
