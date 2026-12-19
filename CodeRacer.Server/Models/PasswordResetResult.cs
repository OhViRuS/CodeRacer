namespace CodeRacer.Server.Models;

/// <summary>Outcome of setting a new password with a reset token.</summary>
public enum PasswordResetResult
{
    /// <summary>The password was changed and the token can no longer be used.</summary>
    Succeeded,

    /// <summary>The token is unknown, expired or already used. The reasons are not told apart.</summary>
    InvalidToken,

    /// <summary>The token is fine, but the new password is too short or the two entries differ.</summary>
    InvalidPassword
}
