using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CodeRacer.Server.Controllers;

/// <summary>
/// Forgotten password endpoints, all anonymous. Asking for and using a reset link are rate limited;
/// checking whether email can be sent is not, because it only reads a setting.
/// Shares the api/users route with <see cref="UsersController"/>.
/// </summary>
[ApiController]
[Route("api/users")]
public class PasswordResetController(IPasswordResetService passwordResetService) : ControllerBase
{
    /// <summary>The same text is returned whether or not the address belongs to an account.</summary>
    public const string RequestAcceptedMessage =
        "If an account with that email address exists, a password reset link has been sent to it.";

    public const string InvalidTokenMessage = "This password reset link is invalid or has expired.";

    // Not const: the length bounds come from PasswordRules, so the text cannot drift from the rule.
    public static readonly string InvalidPasswordMessage =
        $"The password must be at least {PasswordRules.MinimumLength} characters and at most {PasswordRules.MaximumBytes} bytes, and both password fields must match.";

    private readonly IPasswordResetService _passwordResetService = passwordResetService;

    /// <summary>
    /// Tells the website whether reset emails can arrive, so it only offers "Forgot password?" when they can.
    /// </summary>
    [HttpGet("forgot-password/available")]
    public ActionResult<PasswordResetAvailabilityResponse> GetAvailability([FromServices] IEmailDeliveryStatus emailDelivery) =>
        Ok(new PasswordResetAvailabilityResponse(emailDelivery.CanSendEmail));

    /// <summary>
    /// Emails a password reset link when the address belongs to an account.
    /// Always returns 202 (Accepted) with the same message, so the response does not reveal which
    /// addresses are registered. Returns 400 (Bad Request) only for text that is not an email address.
    /// </summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting(RateLimitingOptions.PasswordResetPolicy)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await _passwordResetService.RequestResetAsync(request.Email, cancellationToken);
        return Accepted(new { message = RequestAcceptedMessage });
    }

    /// <summary>
    /// Sets a new password with the token from a reset link.
    /// Returns 204 (No Content) on success,
    /// 400 (Bad Request) if the token is invalid, expired or used, or the password is not acceptable.
    /// </summary>
    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _passwordResetService.ResetPasswordAsync(
            request.Token,
            request.NewPassword,
            request.ConfirmPassword,
            cancellationToken);

        return result switch
        {
            PasswordResetResult.Succeeded => NoContent(),
            PasswordResetResult.InvalidPassword => BadRequest(new { message = InvalidPasswordMessage }),
            _ => BadRequest(new { message = InvalidTokenMessage })
        };
    }
}
