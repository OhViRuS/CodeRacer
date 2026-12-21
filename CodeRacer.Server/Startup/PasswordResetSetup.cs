using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Repositories;
using CodeRacer.Server.Services;
using CodeRacer.Server.Services.Email;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Startup;

/// <summary>Resetting a forgotten password by email, and the email sending it needs.</summary>
public static class PasswordResetSetup
{
    public static IServiceCollection AddCodeRacerPasswordReset(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddSingleton<IPasswordResetNotifier, PasswordResetNotifier>();
        services.AddSingleton<ISecureTokenService, SecureTokenService>();

        // Password reset settings (token lifetime, link address): bound once and validated at startup.
        services.AddOptions<PasswordResetOptions>()
            .Bind(configuration.GetSection(PasswordResetOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Email: requests put emails in a queue and return at once; a background worker sends them.
        // Without Email:Host nothing is sent (see LoggingEmailSender), so the app runs without a mail server.
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueue>());
        services.AddSingleton<IEmailSender>(sp =>
            string.IsNullOrWhiteSpace(sp.GetRequiredService<IOptions<EmailOptions>>().Value.Host)
                ? ActivatorUtilities.CreateInstance<LoggingEmailSender>(sp)
                : ActivatorUtilities.CreateInstance<SmtpEmailSender>(sp));
        services.AddHostedService<EmailDispatcher>();
        return services;
    }
}
