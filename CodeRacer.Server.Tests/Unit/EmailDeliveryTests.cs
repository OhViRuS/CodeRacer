using CodeRacer.Server.Services.Email;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>Which way emails are sent, and whether a player can be offered a reset link at all.</summary>
public class EmailDeliveryTests
{
    // Render's free plan blocks the mail ports, so the web API wins when both are set.
    [Theory]
    [InlineData("key", "smtp.example.com", EmailDeliveryMode.BrevoApi)]
    [InlineData("key", "", EmailDeliveryMode.BrevoApi)]
    [InlineData("", "smtp.example.com", EmailDeliveryMode.Smtp)]
    [InlineData(" ", "", EmailDeliveryMode.LogOnly)]
    [InlineData("", "", EmailDeliveryMode.LogOnly)]
    public void DeliveryMode_FollowsWhatIsConfigured(string apiKey, string host, EmailDeliveryMode expected)
    {
        Assert.Equal(expected, new EmailOptions { ApiKey = apiKey, Host = host }.DeliveryMode);
    }

    [Fact]
    public void Validate_ApiKeyWithoutAValidFromAddress_Fails()
    {
        var result = new EmailOptionsValidator().Validate(null, new EmailOptions { ApiKey = "key", FromAddress = "not-an-address" });

        Assert.True(result.Failed);
        Assert.Contains("Email:FromAddress", result.FailureMessage);
    }

    // In Development the email, with its link, is written to the log, so the flow can still be tried there.
    [Theory]
    [InlineData("key", "", "Production", true)]
    [InlineData("", "smtp.example.com", "Production", true)]
    [InlineData("", "", "Production", false)]
    [InlineData("", "", "Testing", false)]
    [InlineData("", "", "Development", true)]
    public void CanSendEmail_OnlyWhenAnEmailReallyArrivesOrIsLoggedForADeveloper(
        string apiKey,
        string host,
        string environmentName,
        bool expected)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        var status = new EmailDeliveryStatus(
            Options.Create(new EmailOptions { ApiKey = apiKey, Host = host, FromAddress = "noreply@example.com" }),
            environment);

        Assert.Equal(expected, status.CanSendEmail);
    }
}
