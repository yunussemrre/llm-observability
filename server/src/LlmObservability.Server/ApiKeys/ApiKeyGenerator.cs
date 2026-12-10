using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace LlmObservability.Server.ApiKeys;

/// <summary>
/// Creates and hashes project API keys. Pure functions: no database, no clock, easy to test.
/// See ADR 0009 for why a plain SHA-256 (no salt, no bcrypt) is the right choice for random keys.
/// </summary>
internal static class ApiKeyGenerator
{
    /// <summary>256 bits of randomness: guessing a key is not feasible.</summary>
    private const int SecretByteCount = 32;

    /// <summary>32 bytes encode to 43 base64url characters (no padding).</summary>
    private const int SecretCharCount = 43;

    /// <summary>How many characters of the secret are kept in <c>KeyPrefix</c> for display.</summary>
    private const int VisibleSecretCharCount = 8;

    public static int KeyLength => ServerConstants.ApiKeyPrefix.Length + SecretCharCount;

    /// <summary>Generates a new key. The plain key must be shown to the user once and then forgotten.</summary>
    public static GeneratedApiKey Generate()
    {
        // Cryptographically secure randomness (never System.Random for secrets).
        var secret = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretByteCount));
        var plainKey = ServerConstants.ApiKeyPrefix + secret;

        return new GeneratedApiKey(
            PlainKey: plainKey,
            DisplayPrefix: plainKey[..(ServerConstants.ApiKeyPrefix.Length + VisibleSecretCharCount)],
            Hash: Hash(plainKey));
    }

    /// <summary>Lowercase hex SHA-256 of the key (64 characters). This is what the database stores.</summary>
    public static string Hash(string plainKey) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(plainKey)));

    /// <summary>Cheap format check, so obviously invalid input never reaches the database.</summary>
    public static bool HasValidFormat(string? plainKey) =>
        plainKey is not null
        && plainKey.Length == KeyLength
        && plainKey.StartsWith(ServerConstants.ApiKeyPrefix, StringComparison.Ordinal);
}

/// <param name="PlainKey">The full secret key. Never persisted.</param>
/// <param name="DisplayPrefix">Stored as <c>KeyPrefix</c> so the UI can show which key is which.</param>
/// <param name="Hash">Stored as <c>KeyHash</c> and used for lookups.</param>
internal sealed record GeneratedApiKey(string PlainKey, string DisplayPrefix, string Hash);
