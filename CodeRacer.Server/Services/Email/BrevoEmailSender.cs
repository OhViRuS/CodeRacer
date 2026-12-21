using System.Net.Http.Json;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Services.Email;

/// <summary>
/// Sends email through Brevo's web API. It uses HTTPS, so it works on hosts that block the mail ports,
/// such as Render's free plan. See https://developers.brevo.com/docs/send-a-transactional-email.
/// </summary>
public sealed class BrevoEmailSender(IHttpClientFactory httpClientFactory, IOptions<EmailOptions> options) : IEmailSender
{
    public const string HttpClientName = "Brevo";
    public const string SendEmailUrl = "https://api.brevo.com/v3/smtp/email";

    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SendEmailUrl)
        {
            Content = JsonContent.Create(new
            {
                sender = new { name = _options.FromName, email = _options.FromAddress },
                to = new[] { new { email = message.To } },
                subject = message.Subject,
                textContent = message.Body
            })
        };
        request.Headers.Add("api-key", _options.ApiKey);

        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, cancellationToken);

        // Only the status is reported: Brevo's answer could repeat parts of the request.
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Brevo did not accept the email ({(int)response.StatusCode} {response.StatusCode}).",
                inner: null,
                response.StatusCode);
        }
    }
}
