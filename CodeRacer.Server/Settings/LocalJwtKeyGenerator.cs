using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Settings;

/// <summary>
/// Gives Development and the tests a random JWT signing key when none is configured, so no key has
/// to be stored in the repository. Login tokens then last only as long as the app runs, which is
/// fine there. Any other environment still needs its own key and does not start without one.
/// </summary>
public sealed class LocalJwtKeyGenerator(IHostEnvironment environment) : IPostConfigureOptions<JwtOptions>
{
    public const string TestingEnvironmentName = "Testing";

    // Created once per app: every token is signed and checked with the same key while it runs.
    private readonly string _generatedKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    public void PostConfigure(string? name, JwtOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.SecretKey)
            && (environment.IsDevelopment() || environment.IsEnvironment(TestingEnvironmentName)))
        {
            options.SecretKey = _generatedKey;
        }
    }
}
