using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;

namespace CodeRacer.Server.Dtos;

/// <summary>
/// Validates that a string fits within a UTF-8 byte limit (for example, BCrypt's 72-byte ceiling).
/// Unlike <see cref="StringLengthAttribute"/>, multi-byte characters are counted by their UTF-8 byte size.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class MaxUtf8BytesAttribute(int maxBytes)
    : ValidationAttribute("The field {0} must be at most {1} UTF-8 bytes.")
{
    public int MaxBytes { get; } = maxBytes;

    public override bool IsValid(object? value) =>
        value is not string text || Encoding.UTF8.GetByteCount(text) <= MaxBytes;

    public override string FormatErrorMessage(string name) =>
        string.Format(CultureInfo.CurrentCulture, ErrorMessageString, name, MaxBytes);
}
