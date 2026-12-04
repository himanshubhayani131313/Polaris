namespace Car.Domain.Attachments;

public static class AttachmentRules
{
    public const long MaxBytes = 25 * 1024 * 1024;
    public const int MaxFilesPerCar = 20;

    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".heic", ".pdf", ".docx", ".xlsx", ".pptx", ".txt", ".csv"
    };

    public static bool IsAllowedExtension(string? fileName)
    {
        var extension = Path.GetExtension(fileName ?? "");
        return Extensions.Contains(extension);
    }

    public static string? RejectionReason(string? fileName, long sizeBytes, int existingFileCount, ReadOnlySpan<byte> header)
    {
        if (existingFileCount >= MaxFilesPerCar)
            return $"A CAR can have at most {MaxFilesPerCar} files.";
        if (sizeBytes <= 0)
            return "The file is empty.";
        if (sizeBytes > MaxBytes)
            return "Each file must be 25 MB or smaller.";
        if (!IsAllowedExtension(fileName))
            return "That file type is not allowed. Use JPG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, or CSV.";
        if (!HasAllowedSignature(Path.GetExtension(fileName!), header))
            return "The file content does not match its extension.";
        return null;
    }

    public static bool HasAllowedSignature(string extension, ReadOnlySpan<byte> header)
    {
        extension = extension.ToLowerInvariant();
        return extension switch
        {
            ".jpg" or ".jpeg" => StartsWith(header, 0xFF, 0xD8, 0xFF),
            ".png" => StartsWith(header, 0x89, 0x50, 0x4E, 0x47),
            ".pdf" => StartsWith(header, 0x25, 0x50, 0x44, 0x46),
            ".docx" or ".xlsx" or ".pptx" => StartsWith(header, 0x50, 0x4B, 0x03, 0x04),
            ".txt" or ".csv" => IsPlainText(header),
            ".heic" => IsHeic(header),
            _ => false
        };
    }

    private static bool StartsWith(ReadOnlySpan<byte> header, params byte[] magic) =>
        header.Length >= magic.Length && header[..magic.Length].SequenceEqual(magic);

    private static bool IsPlainText(ReadOnlySpan<byte> header)
{
    if (header.Length == 0 || header.Contains((byte)0))
        return false;
    if (StartsWith(header, 0x4D, 0x5A) || StartsWith(header, 0x50, 0x4B) || StartsWith(header, 0x7F, 0x45, 0x4C, 0x46))
        return false;
    return true;
}

private static bool IsHeic(ReadOnlySpan<byte> header)
    {
        if (header.Length < 12)
            return false;
        var brand = System.Text.Encoding.ASCII.GetString(header.Slice(8, 4));
        return header[4] == (byte)'f' && header[5] == (byte)'t' && header[6] == (byte)'y' && header[7] == (byte)'p'
            && brand is "heic" or "heix" or "heif" or "mif1";
    }
}
