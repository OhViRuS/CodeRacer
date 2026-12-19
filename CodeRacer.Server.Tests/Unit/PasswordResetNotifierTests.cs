using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Tests for the emails of the password reset flow and for giving a link back when its email fails.
/// </summary>
public class PasswordResetNotifierTests
{
    private readonly RecordingEmailQueue _emails = new();
    private readonly IPasswordResetRepository _tokens = Substitute.For<IPasswordResetRepository>();
    private readonly PasswordResetNotifier _notifier;

    private readonly User _user = new()
    {
        Id = Guid.NewGuid(),
        UserName = "racer",
        Email = "racer@example.com",
        PasswordHash = "hash"
    };

    public PasswordResetNotifierTests()
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => _tokens);
        var scopes = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        var options = Options.Create(new PasswordResetOptions { PublicBaseUrl = "https://coderacer.example/" });
        _notifier = new PasswordResetNotifier(_emails, options, scopes);
    }

    [Fact]
    public void SendResetLink_QueuesTheLinkWithTheEscapedToken()
    {
        // Act
        _notifier.SendResetLink(_user, "a+b/c", "hash");

        // Assert
        var message = Assert.Single(_emails.Messages);
        Assert.Equal("racer@example.com", message.To);
        Assert.Equal("Reset your CodeRacer password", message.Subject);
        Assert.Contains("https://coderacer.example/?reset=a%2Bb%2Fc", message.Body);
        Assert.Contains("30 minutes", message.Body);
    }

    [Fact]
    public async Task SendResetLink_WhenTheEmailFails_TheCallbackDeletesThatToken()
    {
        // Arrange
        _notifier.SendResetLink(_user, "token", "hash-of-token");
        var message = Assert.Single(_emails.Messages);

        // Act - what the email worker does after a failed send
        await message.OnSendFailed!(CancellationToken.None);

        // Assert
        await _tokens.Received(1).RemoveByHashAsync("hash-of-token", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SendPasswordChanged_QueuesAnEmailThatHasNothingToUndo()
    {
        // Act
        _notifier.SendPasswordChanged(_user);

        // Assert
        var message = Assert.Single(_emails.Messages);
        Assert.Equal("Your CodeRacer password was changed", message.Subject);
        Assert.Null(message.OnSendFailed);
    }
}
