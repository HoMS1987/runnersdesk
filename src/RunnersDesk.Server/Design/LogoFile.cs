using System.Buffers.Binary;
using System.Globalization;
using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Design;

/// <summary>Checks a logo before it is stored. Otherwise a broken one would be noticed on race day, when no list can be printed.</summary>
internal static class LogoFile
{
    /// <summary>Longest side in pixels. On paper the logo is 2 cm high, and the page makes every picture smaller before it sends it.</summary>
    public const int MaxPixels = 800;

    /// <summary>Room for a picture of that size that cannot be packed any smaller: four bytes for each pixel.</summary>
    public const int MaxBytes = 3 * 1024 * 1024;

    /// <summary>Signature, length and name of the first part, width and height.</summary>
    private const int HeaderLength = 24;

    private static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Whether the file is a PNG that fits and that the PDFs can show.</summary>
    /// <param name="file">The file.</param>
    /// <param name="documents">Creates a list to try it.</param>
    public static bool IsUsable(byte[] file, PdfDocuments documents)
    {
        // The size comes first: a small file can unpack to a picture that fills the memory.
        if (file.Length < HeaderLength || !file.AsSpan().StartsWith(Signature)) return false;
        uint width = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(16));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(20));
        if (width is 0 or > MaxPixels || height is 0 or > MaxPixels) return false;

        ResultList empty = new(
            "", "", Location: null, default, ResultListKind.Overall, Groups: [], Unplaced: [], [ResultListColumn.Name], NameDisplay.Full, Tenths: false, default);
        try
        {
            documents.ResultList(empty, new ClubDesign("", ClubDesigns.ProductColor, file), CultureInfo.InvariantCulture);
            return true;
        }
        // The library reports a damaged picture with many different exceptions.
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return false;
        }
    }
}
