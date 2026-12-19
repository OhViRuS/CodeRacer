namespace CodeRacer.Server.Models;

/// <summary>
/// The password rules shared by registration and password reset, so they cannot drift apart.
/// </summary>
public static class PasswordRules
{
    public const int MinimumLength = 8;

    /// <summary>True when the password is not blank, matches its confirmation and is long enough.</summary>
    public static bool IsAcceptable(string? password, string? confirmation) =>
        !string.IsNullOrWhiteSpace(password)
        && password == confirmation
        && password.Length >= MinimumLength;
}
