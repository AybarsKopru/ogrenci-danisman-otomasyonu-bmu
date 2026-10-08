namespace StudentAdvisory.Infrastructure.Security;

public sealed class EncryptionOptions
{
    public const string SectionName = "Encryption";

    /// <summary>Base64 biçiminde 32 baytlık anahtar. Üretmek için: <c>openssl rand -base64 32</c></summary>
    public string Key { get; set; } = string.Empty;

    public static bool IsValidKey(string? key)
    {
        Span<byte> buffer = stackalloc byte[64];
        return !string.IsNullOrWhiteSpace(key)
            && Convert.TryFromBase64String(key, buffer, out var written)
            && written == AesGcmFieldEncryptor.KeySize;
    }

    public byte[] GetKeyBytes() => Convert.FromBase64String(Key);
}
