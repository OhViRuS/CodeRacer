using CodeRacer.Server.Controllers;
using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Controller tests for PasswordResetController, called directly with an NSubstitute service.
/// </summary>
public class PasswordResetControllerTests
{
    private readonly IPasswordResetService _service = Substitute.For<IPasswordResetService>();
    private readonly PasswordResetController _controller;

    public PasswordResetControllerTests()
    {
        _controller = new PasswordResetController(_service);
    }

    private static string MessageOf(IActionResult result)
    {
        var value = result switch
        {
            AcceptedResult accepted => accepted.Value,
            BadRequestObjectResult badRequest => badRequest.Value,
            _ => null
        };

        return (string)value!.GetType().GetProperty("message")!.GetValue(value)!;
    }

    [Theory]
    [InlineData("racer@example.com")]
    [InlineData("nobody@example.com")]
    public async Task ForgotPassword_AnyEmail_ReturnsTheSameAcceptedMessage(string email)
    {
        // Act
        var result = await _controller.ForgotPassword(new ForgotPasswordRequest(email), CancellationToken.None);

        // Assert - known and unknown addresses cannot be told apart
        Assert.IsType<AcceptedResult>(result);
        Assert.Equal(PasswordResetController.RequestAcceptedMessage, MessageOf(result));
        await _service.Received(1).RequestResetAsync(email, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResetPassword_Succeeded_ReturnsNoContent()
    {
        // Arrange
        _service.ResetPasswordAsync("token", "NewPassword123", "NewPassword123", Arg.Any<CancellationToken>())
            .Returns(PasswordResetResult.Succeeded);

        // Act
        var result = await _controller.ResetPassword(
            new ResetPasswordRequest("token", "NewPassword123", "NewPassword123"),
            CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task ResetPassword_InvalidToken_ReturnsBadRequestWithGenericMessage()
    {
        // Arrange
        _service.ResetPasswordAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(PasswordResetResult.InvalidToken);

        // Act
        var result = await _controller.ResetPassword(
            new ResetPasswordRequest("token", "NewPassword123", "NewPassword123"),
            CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(PasswordResetController.InvalidTokenMessage, MessageOf(result));
    }

    [Fact]
    public async Task ResetPassword_InvalidPassword_ReturnsBadRequestAboutThePassword()
    {
        // Arrange
        _service.ResetPasswordAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(PasswordResetResult.InvalidPassword);

        // Act
        var result = await _controller.ResetPassword(
            new ResetPasswordRequest("token", "NewPassword123", "Different123"),
            CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(PasswordResetController.InvalidPasswordMessage, MessageOf(result));
    }
}
