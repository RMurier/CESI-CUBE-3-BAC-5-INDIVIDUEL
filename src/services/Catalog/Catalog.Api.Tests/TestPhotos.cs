namespace Catalog.Api.Tests;

/// <summary>Photos minimales : seuls les octets de signature comptent pour l'API.</summary>
internal static class TestPhotos
{
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 4, 5, 6];
    public static readonly byte[][] One = [Png];
}
