using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Moderation.Api.Domain;
using SkiaSharp;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace Moderation.Api.Infrastructure;

/// <summary>
/// Modèle libre Falconsai/nsfw_image_detection (Apache 2.0), copié dans l'image Docker. Il tourne dans ce service :
/// aucune photo n'est envoyée à un tiers (ADR 0037).
/// </summary>
public sealed class OnnxPhotoAnalyzer(IConfiguration configuration) : IPhotoAnalyzer, IDisposable
{
    private const int Side = 224;
    private const long MaxPixels = 40_000_000;

    private readonly Lazy<InferenceSession> _session = new(() => Load(configuration["PhotoAnalysis:ModelPath"]));

    public double ScoreShockingContent(byte[] photo)
    {
        DenseTensor<float> input = ToTensor(photo);
        using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> output =
            _session.Value.Run([NamedOnnxValue.CreateFromTensor("pixel_values", input)]);
        float[] logits = output[0].AsEnumerable<float>().ToArray();
        // Deux classes : 0 « normale », 1 « choquante ».
        return 1 / (1 + Math.Exp(logits[0] - logits[1]));
    }

    public void Dispose()
    {
        if (_session.IsValueCreated) _session.Value.Dispose();
    }

    private static InferenceSession Load(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException("Configuration 'PhotoAnalysis:ModelPath' manquante.");
        // Un seul cœur et pas de réserve de mémoire : le pod est petit, et un article attend très bien une seconde.
        using SessionOptions options = new() { IntraOpNumThreads = 1, InterOpNumThreads = 1, EnableCpuMemArena = false };
        return new InferenceSession(path, options);
    }

    private static DenseTensor<float> ToTensor(byte[] photo)
    {
        using SKData data = SKData.CreateCopy(photo);
        using SKCodec codec = SKCodec.Create(data) ?? throw new InvalidDataException("Image illisible.");
        // Lu avant de décoder : une petite image peut annoncer des dimensions énormes pour épuiser la mémoire.
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels) throw new InvalidDataException("Image trop grande.");

        // Seule la première image serait contrôlée : « acTL » est la marque d'un PNG animé.
        if (codec.FrameCount > 1 || photo.AsSpan().IndexOf("acTL"u8) >= 0) throw new InvalidDataException("Image animée.");

        using SKBitmap original = SKBitmap.Decode(codec) ?? throw new InvalidDataException("Image illisible.");
        using SKBitmap resized = original.Resize(new SKImageInfo(Side, Side, SKColorType.Rgba8888), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            ?? throw new InvalidDataException("Image illisible.");

        // Le modèle attend tous les rouges, puis tous les verts, puis tous les bleus.
        const int Plane = Side * Side;
        float[] values = new float[3 * Plane];
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                SKColor pixel = resized.GetPixel(x, y);
                int index = (y * Side) + x;
                values[index] = Normalize(pixel.Red);
                values[Plane + index] = Normalize(pixel.Green);
                values[(2 * Plane) + index] = Normalize(pixel.Blue);
            }
        }
        return new DenseTensor<float>(values, [1, 3, Side, Side]);
    }

    /// <summary>De 0..255 à -1..1, comme à l'entraînement du modèle.</summary>
    private static float Normalize(byte value) => (value / 127.5f) - 1f;
}
