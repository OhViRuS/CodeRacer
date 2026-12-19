using System.Net;
using System.Net.Mail;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Services.Email;

/// <summary>
/// Sends email through an SMTP server configured in <see cref="EmailOptions"/>, using the
/// framework's built-in SmtpClient so no extra package is needed.
/// </summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var mail = new MailMessage
        {
            From = new MailAddress(_options.FromAddress, _options.FromName),
            Subject = message.Subject,
            Body = message.Body,
            IsBodyHtml = false
        };
        mail.To.Add(new MailAddress(message.To));

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.UseTls
        };

        if (!string.IsNullOrEmpty(_options.UserName))
        {
            client.Credentials = new NetworkCredential(_options.UserName, _options.Password);
        }

        await client.SendMailAsync(mail).WaitAsync(cancellationToken);
    }
}
