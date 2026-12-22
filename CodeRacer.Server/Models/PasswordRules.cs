using System.Text;

namespace CodeRacer.Server.Models;

/// <summary>
/// The password rules shared by registration and password reset, so they cannot drift apart.
/// </summary>
public static class PasswordRules
{
    public const int MinimumLength = 8;

    /// <summary>BCrypt hashes at most 72 UTF-8 bytes; longer passwords would be silently truncated.</summary>
    public const int MaximumBytes = 72;

    public const string LengthErrorMessage =
        "The password must be at least 8 characters and at most 72 bytes.";

    /// <summary>True when the password is not blank, matches its confirmation and fits the length bounds.</summary>
    public static bool IsAcceptable(string? password, string? confirmation) =>
        !string.IsNullOrWhiteSpace(password)
        && password == confirmation
        && password.Length >= MinimumLength
        && Encoding.UTF8.GetByteCount(password) <= MaximumBytes;
}
