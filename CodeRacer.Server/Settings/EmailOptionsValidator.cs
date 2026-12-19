using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Settings;

/// <summary>
/// Checks <see cref="EmailOptions"/> at startup. Once a mail server is configured, the sender
/// address must be set too: there is no default, because a made-up default address would send
/// real emails from an address that does not exist.
/// </summary>
public class EmailOptionsValidator : IValidateOptions<EmailOptions>
{
    public ValidateOptionsResult Validate(string? name, EmailOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Host))
        {
            return ValidateOptionsResult.Success;
        }

        if (!MailAddress.TryCreate(options.FromAddress, out _))
        {
            return ValidateOptionsResult.Fail(
                "Email:FromAddress must be a valid email address when Email:Host is set.");
        }

        return ValidateOptionsResult.Success;
    }
}
