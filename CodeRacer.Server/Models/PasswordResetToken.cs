using System.ComponentModel.DataAnnotations;

namespace CodeRacer.Server.Models;

/// <summary>
/// A single-use password reset token. Only the SHA-256 hash of the token is stored, so a copy
/// of the database cannot be used to reset anyone's password. The row is deleted when the token
/// is used.
/// </summary>
public class PasswordResetToken
{
    /// <summary>Length of a SHA-256 hash written as hexadecimal text.</summary>
    public const int TokenHashLength = 64;

    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    [Required]
    [MaxLength(TokenHashLength)]
    public string TokenHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }
}
