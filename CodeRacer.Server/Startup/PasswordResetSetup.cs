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
        // The settings decide how (see EmailDeliveryMode): Brevo's web API, an SMTP server, or only the log,
        // so the app also runs without any mail service.
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueue>());
        services.AddHttpClient(BrevoEmailSender.HttpClientName, (sp, client) =>
            client.Timeout = TimeSpan.FromSeconds(sp.GetRequiredService<IOptions<EmailOptions>>().Value.TimeoutSeconds));
        services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<IOptions<EmailOptions>>().Value.DeliveryMode switch
        {
            EmailDeliveryMode.BrevoApi => ActivatorUtilities.CreateInstance<BrevoEmailSender>(sp),
            EmailDeliveryMode.Smtp => ActivatorUtilities.CreateInstance<SmtpEmailSender>(sp),
            _ => ActivatorUtilities.CreateInstance<LoggingEmailSender>(sp)
        });
        // Tells the website whether to offer "Forgot password?" at all.
        services.AddSingleton<IEmailDeliveryStatus, EmailDeliveryStatus>();
        services.AddHostedService<EmailDispatcher>();
        return services;
    }
}
