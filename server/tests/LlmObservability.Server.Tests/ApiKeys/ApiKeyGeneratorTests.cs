using LlmObservability.Server.ApiKeys;

namespace LlmObservability.Server.Tests.ApiKeys;

public sealed class ApiKeyGeneratorTests
{
    [Fact]
    public void Generated_key_has_prefix_and_expected_length()
    {
        var key = ApiKeyGenerator.Generate();

        Assert.StartsWith(ServerConstants.ApiKeyPrefix, key.PlainKey, StringComparison.Ordinal);
        Assert.Equal(ApiKeyGenerator.KeyLength, key.PlainKey.Length);
        Assert.True(ApiKeyGenerator.HasValidFormat(key.PlainKey));
    }

    [Fact]
    public void Generated_keys_are_unique()
    {
        var keys = Enumerable.Range(0, 1000).Select(_ => ApiKeyGenerator.Generate().PlainKey).ToHashSet();

        Assert.Equal(1000, keys.Count);
    }

    [Fact]
    public void Display_prefix_is_the_start_of_the_key_but_hides_the_secret()
    {
        var key = ApiKeyGenerator.Generate();

        Assert.StartsWith(key.DisplayPrefix, key.PlainKey, StringComparison.Ordinal);
        Assert.Equal(ServerConstants.ApiKeyPrefix.Length + 8, key.DisplayPrefix.Length);
    }

    [Fact]
    public void Hash_is_deterministic_64_char_lowercase_hex_and_does_not_contain_the_key()
    {
        var key = ApiKeyGenerator.Generate();

        var hash = ApiKeyGenerator.Hash(key.PlainKey);

        Assert.Equal(key.Hash, hash);
        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.DoesNotContain(key.PlainKey, hash, StringComparison.Ordinal);
    }

    [Fact]
    public void Hash_matches_known_sha256_value()
    {
        // SHA-256("abc") from the FIPS 180-2 test vectors: proves we really use SHA-256 + hex.
        Assert.Equal(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            ApiKeyGenerator.Hash("abc"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("llmobs_tooshort")]
    [InlineData("wrongprefix_0123456789012345678901234567890123456789012")]
    public void Malformed_keys_are_rejected_by_format_check(string? candidate)
    {
        Assert.False(ApiKeyGenerator.HasValidFormat(candidate));
    }
}
