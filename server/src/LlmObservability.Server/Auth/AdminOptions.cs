using System.Security.Cryptography;
using System.Text;

namespace LlmObservability.Server.Auth;

/// <summary>
/// The single dashboard admin (ADR 0005). Config section <c>Admin</c>: env vars <c>Admin__Username</c> /
/// <c>Admin__Password</c>, or user-secrets in development. Required: the server refuses to start without them.
/// </summary>
internal sealed class AdminOptions
{
    public const string SectionName = "Admin";

    /// <summary>The password from <c>deploy/.env.example</c>; a warning is logged while it is still in use.</summary>
    public const string ExamplePassword = "change-me";

    public string Username { get; set; } = "";

    public string Password { get; set; } = "";

    /// <summary>
    /// Constant-time check of both fields. Hashing first makes both sides the same length, so neither the
    /// length nor the position of the first wrong character can be measured from the response time.
    /// </summary>
    public bool Matches(string username, string password) =>
        FixedTimeEquals(Username, username) & FixedTimeEquals(Password, password); // '&': always check both

    private static bool FixedTimeEquals(string expected, string actual) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
            SHA256.HashData(Encoding.UTF8.GetBytes(actual)));
}
