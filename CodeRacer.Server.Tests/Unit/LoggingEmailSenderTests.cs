using CodeRacer.Server.Models;
using CodeRacer.Server.Services.Email;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// The fallback sender must never write a reset link to the log outside development.
/// </summary>
public class LoggingEmailSenderTests
{
    private static readonly EmailMessage Message =
        new("racer@example.com", "Reset", "Open https://coderacer.example/?reset=SECRET-TOKEN");

    private static (LoggingEmailSender Sender, FakeLogger<LoggingEmailSender> Logger) Create(string environmentName)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        var logger = new FakeLogger<LoggingEmailSender>();
        return (new LoggingEmailSender(environment, logger), logger);
    }

    [Fact]
    public async Task InDevelopment_LogsTheWholeEmailSoTheFlowCanBeTried()
    {
        // Arrange
        var (sender, logger) = Create(Environments.Development);

        // Act
        await sender.SendAsync(Message, CancellationToken.None);

        // Assert
        var entry = Assert.Single(logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("SECRET-TOKEN", entry.Message);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task OutsideDevelopment_LogsOnlyAWarningWithoutTheContent(string environmentName)
    {
        // Arrange
        var (sender, logger) = Create(environmentName);

        // Act
        await sender.SendAsync(Message, CancellationToken.None);

        // Assert
        var entry = Assert.Single(logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.DoesNotContain("SECRET-TOKEN", entry.Message);
        Assert.DoesNotContain("racer@example.com", entry.Message);
    }
}
