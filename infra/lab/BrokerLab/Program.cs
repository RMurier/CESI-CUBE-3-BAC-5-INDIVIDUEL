using System.Collections.Concurrent;
using System.Diagnostics;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

// Expérimentation RabbitMQ sur K3s : exerce le vrai bus et le vrai consumer de Collector.Messaging.
// Lancé par ../broker-experiment.sh, qui fournit l'adresse du broker, ses identifiants et kubectl.
IOptions<RabbitMqOptions> options = Options.Create(new RabbitMqOptions
{
    HostName = Env("LAB_BROKER_HOST"),
    UserName = Env("LAB_BROKER_USER"),
    Password = Env("LAB_BROKER_PASSWORD"),
    ExchangeName = "lab.events",
});
string[] kubectl = Env("LAB_KUBECTL").Split(' ', StringSplitOptions.RemoveEmptyEntries);
IServiceScopeFactory scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
RabbitMqEventBus bus = new(options, new HttpContextAccessor());
bool allPassed = true;

// Deux files durables : la première survit sans consumer, la seconde garde le sien pendant les pannes.
LabConsumer<ArticleSubmittedEvent> articles = NewArticles();
LabConsumer<PriceChangedEvent> prices = new(options, "lab.price-changed", scopes, e => e.ArticleId, e => e.ChangedAt);
await articles.StartAsync(default);
await prices.StartAsync(default);
await WaitAsync(async () => await ConsumersAsync("lab.article-submitted") == 1 && await ConsumersAsync("lab.price-changed") == 1, 30);
await PurgeAsync();

// S1. Nominal : 1000 événements, consumer actif.
HashSet<Guid> sent = await PublishArticlesAsync(1000);
await WaitAsync(() => Task.FromResult(articles.Received.Count >= 1000), 30);
double[] latencies = articles.LatenciesMs.Order().ToArray();
Report("S1 nominal", Missing(sent, articles) == 0,
    $"envoyés=1000 reçus={articles.Received.Count} perdus={Missing(sent, articles)} latence_ms p50={Percentile(latencies, 50):F1} p95={Percentile(latencies, 95):F1} max={latencies[^1]:F1}");

// S2. Consumer arrêté : la file retient, puis se vide au retour.
await articles.StopAsync(default);
await WaitAsync(async () => await ConsumersAsync("lab.article-submitted") == 0, 15);
sent = await PublishArticlesAsync(500);
await WaitAsync(async () => await DepthAsync("lab.article-submitted") == 500, 15);
uint held = await DepthAsync("lab.article-submitted");
articles = NewArticles();
Stopwatch clock = Stopwatch.StartNew();
await articles.StartAsync(default);
await WaitAsync(() => Task.FromResult(articles.Received.Count >= 500), 30);
Report("S2 consumer arrêté", held == 500 && Missing(sent, articles) == 0,
    $"retenus={held}/500 perdus={Missing(sent, articles)} rattrapage_ms={clock.ElapsedMilliseconds}");

// S3. Broker recréé, file non vide ; le bus et le consumer des prix restent ouverts.
await articles.StopAsync(default);
await WaitAsync(async () => await ConsumersAsync("lab.article-submitted") == 0, 15);
sent = await PublishArticlesAsync(500);
await WaitAsync(async () => await DepthAsync("lab.article-submitted") == 500, 15);
clock.Restart();
await KubectlAsync("rollout", "restart", "statefulset/collector-rabbitmq");
await KubectlAsync("rollout", "status", "statefulset/collector-rabbitmq", "--timeout=120s");
await WaitAsync(BrokerAnswersAsync, 90);
long downMs = clock.ElapsedMilliseconds;
uint kept = await DepthAsync("lab.article-submitted");
bool consumerBack = await WaitAsync(async () => await ConsumersAsync("lab.price-changed") == 1, 30);
int pricesBefore = prices.Received.Count;
await bus.PublishAsync(new PriceChangedEvent(Guid.NewGuid(), "Labo", 10m, 12m, DateTimeOffset.UtcNow));
bool priceReceived = await WaitAsync(() => Task.FromResult(prices.Received.Count > pricesBefore), 15);
articles = NewArticles();
await articles.StartAsync(default);
await WaitAsync(() => Task.FromResult(articles.Received.Count >= kept), 30);
Report("S3 broker recréé", kept == 500 && Missing(sent, articles) == 0 && consumerBack && priceReceived,
    $"conservés={kept}/500 perdus={Missing(sent, articles)} indisponibilité_ms={downMs} consumer_reconnecté={consumerBack} bus_reconnecté={priceReceived}");

// S4. Message empoisonné : 5 tentatives, puis abandon, sans boucle.
LabConsumer<ArticlePublishedEvent> poison = new(options, "lab.poison", scopes, e => e.ArticleId, e => e.PublishedAt, alwaysFail: true);
await poison.StartAsync(default);
await WaitAsync(async () => await ConsumersAsync("lab.poison") == 1, 15);
await bus.PublishAsync(new ArticlePublishedEvent(Guid.NewGuid(), Guid.NewGuid(), "Labo", 10m, DateTimeOffset.UtcNow));
await WaitAsync(() => Task.FromResult(poison.Attempts >= 5), 15);
await Task.Delay(3000);
Report("S4 message empoisonné", poison.Attempts == 5 && await DepthAsync("lab.poison") == 0,
    $"tentatives={poison.Attempts} restants={await DepthAsync("lab.poison")}");
await poison.StopAsync(default);

// S5. Broker absent : que voient un service qui publie et un service qui démarre ?
await KubectlAsync("scale", "statefulset/collector-rabbitmq", "--replicas=0");
await WaitAsync(async () => !await BrokerAnswersAsync(), 60);
clock.Restart();
string publishError = await ErrorOfAsync(() => bus.PublishAsync(new PriceChangedEvent(Guid.NewGuid(), "Labo", 10m, 12m, DateTimeOffset.UtcNow)));
long publishMs = clock.ElapsedMilliseconds;
LabConsumer<ArticleSubmittedEvent> late = NewArticles();
clock.Restart();
string startError = await ErrorOfAsync(async () => { await late.StartAsync(default); await late.ExecuteTask!; });
long startMs = clock.ElapsedMilliseconds;
await KubectlAsync("scale", "statefulset/collector-rabbitmq", "--replicas=1");
bool brokerBack = await WaitAsync(BrokerAnswersAsync, 120);
pricesBefore = prices.Received.Count;
bool resumed = await WaitAsync(async () => await ConsumersAsync("lab.price-changed") == 1, 60);
await bus.PublishAsync(new PriceChangedEvent(Guid.NewGuid(), "Labo", 10m, 12m, DateTimeOffset.UtcNow));
resumed &= await WaitAsync(() => Task.FromResult(prices.Received.Count > pricesBefore), 15);
Report("S5 broker absent", brokerBack && resumed,
    $"publication={publishError} en {publishMs} ms ; démarrage_consumer={startError} en {startMs} ms ; reprise={resumed}");

await articles.StopAsync(default);
await prices.StopAsync(default);
await RemoveLabObjectsAsync();
return allPassed ? 0 : 1;

static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"{name} manquante");

static double Percentile(double[] sorted, int p) => sorted[(int)Math.Ceiling(p / 100.0 * sorted.Length) - 1];

static int Missing(HashSet<Guid> expected, LabConsumer<ArticleSubmittedEvent> consumer) => expected.Count(id => !consumer.Received.ContainsKey(id));

static async Task<bool> WaitAsync(Func<Task<bool>> condition, int seconds)
{
    Stopwatch clock = Stopwatch.StartNew();
    while (clock.Elapsed.TotalSeconds < seconds)
    {
        if (await condition())
        {
            return true;
        }

        await Task.Delay(100);
    }

    return false;
}

static async Task<string> ErrorOfAsync(Func<Task> action)
{
    try
    {
        await action();
        return "aucune erreur";
    }
    catch (Exception ex)
    {
        return ex.GetType().Name;
    }
}

void Report(string scenario, bool passed, string details)
{
    allPassed &= passed;
    Console.WriteLine($"{(passed ? "OK   " : "ÉCHEC")} {scenario} | {details}");
}

LabConsumer<ArticleSubmittedEvent> NewArticles() => new(options, "lab.article-submitted", scopes, e => e.ArticleId, e => e.SubmittedAt);

async Task<HashSet<Guid>> PublishArticlesAsync(int count)
{
    HashSet<Guid> ids = [];
    for (int i = 0; i < count; i++)
    {
        Guid id = Guid.NewGuid();
        ids.Add(id);
        await bus.PublishAsync(new ArticleSubmittedEvent(id, Guid.NewGuid(), Guid.NewGuid(), "Labo", "Article de laboratoire", 40m, 5m, DateTimeOffset.UtcNow));
    }

    return ids;
}

// Connexion d'observation courte et séparée : elle ne masque pas l'état de celles qu'on teste.
async Task<T> ObserveAsync<T>(Func<IChannel, Task<T>> read)
{
    ConnectionFactory factory = new()
    {
        HostName = options.Value.HostName,
        UserName = options.Value.UserName,
        Password = options.Value.Password,
        RequestedConnectionTimeout = TimeSpan.FromSeconds(3),
    };
    await using IConnection connection = await factory.CreateConnectionAsync();
    await using IChannel channel = await connection.CreateChannelAsync();
    return await read(channel);
}

async Task<uint> DepthAsync(string queue) => await ObserveAsync(async c => (await c.QueueDeclarePassiveAsync(queue)).MessageCount);

async Task<uint> ConsumersAsync(string queue)
{
    try
    {
        return await ObserveAsync(async c => (await c.QueueDeclarePassiveAsync(queue)).ConsumerCount);
    }
    catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
    {
        return 0; // file pas encore déclarée par le consumer
    }
}

async Task<bool> BrokerAnswersAsync()
{
    try
    {
        return await ObserveAsync(_ => Task.FromResult(true));
    }
    catch (Exception)
    {
        return false;
    }
}

async Task PurgeAsync()
{
    await ObserveAsync(async c => await c.QueuePurgeAsync("lab.article-submitted") + await c.QueuePurgeAsync("lab.price-changed"));
}

async Task RemoveLabObjectsAsync()
{
    await ObserveAsync(async c =>
    {
        foreach (string queue in new[] { "lab.article-submitted", "lab.price-changed", "lab.poison" })
        {
            await c.QueueDeleteAsync(queue);
        }

        await c.ExchangeDeleteAsync("lab.events");
        return true;
    });
}

async Task KubectlAsync(params string[] arguments)
{
    using Process process = Process.Start(new ProcessStartInfo(kubectl[0], [.. kubectl[1..], .. arguments]) { RedirectStandardOutput = true })!;
    await process.StandardOutput.ReadToEndAsync();
    await process.WaitForExitAsync();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"kubectl {string.Join(' ', arguments)} : code {process.ExitCode}");
    }
}

/// <summary>Consumer du labo : n'ajoute à celui de production qu'un comptage.</summary>
internal sealed class LabConsumer<TEvent>(
    IOptions<RabbitMqOptions> options,
    string queue,
    IServiceScopeFactory scopes,
    Func<TEvent, Guid> id,
    Func<TEvent, DateTimeOffset> sentAt,
    bool alwaysFail = false) : RabbitMqConsumer<TEvent>(options, queue, scopes, NullLogger.Instance)
    where TEvent : class
{
    private int _attempts;

    public ConcurrentDictionary<Guid, bool> Received { get; } = new();

    public ConcurrentBag<double> LatenciesMs { get; } = [];

    public int Attempts => _attempts;

    protected override Task HandleAsync(TEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _attempts);
        if (alwaysFail)
        {
            throw new InvalidOperationException("Message empoisonné du labo");
        }

        LatenciesMs.Add((DateTimeOffset.UtcNow - sentAt(message)).TotalMilliseconds);
        Received[id(message)] = true;
        return Task.CompletedTask;
    }
}
