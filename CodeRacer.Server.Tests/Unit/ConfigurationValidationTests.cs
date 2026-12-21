using System.ComponentModel.DataAnnotations;
using CodeRacer.Server.Models;
using CodeRacer.Server.Settings;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Settings that must be set outside development fail at startup instead of sending broken emails,
/// and the password rules are the same everywhere.
/// </summary>
public class ConfigurationValidationTests
{
    private static bool IsValid(object options) =>
        Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true);

    [Fact]
    public void PasswordResetOptions_WithoutPublicBaseUrl_AreInvalid()
    {
        // The link address has no default, so a forgotten production setting stops the app
        // from starting instead of emailing localhost links.
        Assert.False(IsValid(new PasswordResetOptions()));
    }

    [Fact]
    public void PasswordResetOptions_WithAnAddress_AreValid()
    {
        Assert.True(IsValid(new PasswordResetOptions { PublicBaseUrl = "https://coderacer.example" }));
    }

    [Fact]
    public void EmailOptions_WithoutHost_NeedNoFromAddress()
    {
        var result = new EmailOptionsValidator().Validate(null, new EmailOptions());

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-address")]
    public void EmailOptions_WithHostButNoValidFromAddress_Fail(string fromAddress)
    {
        var options = new EmailOptions { Host = "smtp.example.com", FromAddress = fromAddress };

        var result = new EmailOptionsValidator().Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains("Email:FromAddress", result.FailureMessage);
    }

    [Fact]
    public void EmailOptions_WithHostAndFromAddress_AreValid()
    {
        var options = new EmailOptions { Host = "smtp.example.com", FromAddress = "no-reply@coderacer.example" };

        Assert.True(new EmailOptionsValidator().Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData("Password123", "Password123", true)]
    [InlineData("Password123", "Different123", false)]
    [InlineData("short", "short", false)]
    [InlineData("        ", "        ", false)]
    [InlineData(null, null, false)]
    public void PasswordRules_AcceptOnlyMatchingPasswordsOfEnoughLength(string? password, string? confirmation, bool expected)
    {
        Assert.Equal(expected, PasswordRules.IsAcceptable(password, confirmation));
    }

    [Fact]
    public void PasswordRules_RejectPasswordsExceedingBcryptByteLimit()
    {
        var maxAscii = new string('a', PasswordRules.MaximumLength);
        var tooLongAscii = new string('a', PasswordRules.MaximumLength + 1);
        // 37 two-byte UTF-8 characters = 74 bytes (> 72), even though .Length is only 37.
        var tooManyUtf8Bytes = new string('ą', 37);

        Assert.True(PasswordRules.IsAcceptable(maxAscii, maxAscii));
        Assert.False(PasswordRules.IsAcceptable(tooLongAscii, tooLongAscii));
        Assert.False(PasswordRules.IsAcceptable(tooManyUtf8Bytes, tooManyUtf8Bytes));
    }
}
