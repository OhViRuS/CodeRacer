using System.ComponentModel.DataAnnotations;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

public class LocalJwtKeyGeneratorTests
{
    private static LocalJwtKeyGenerator CreateGenerator(string environmentName)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        return new LocalJwtKeyGenerator(environment);
    }

    private static JwtOptions PostConfigure(LocalJwtKeyGenerator generator, string secretKey = "")
    {
        var options = new JwtOptions { SecretKey = secretKey };
        generator.PostConfigure(null, options);
        return options;
    }

    [Theory]
    [InlineData("Development")]
    [InlineData(LocalJwtKeyGenerator.TestingEnvironmentName)]
    public void PostConfigure_LocalEnvironmentWithoutAKey_CreatesAValidRandomKey(string environmentName)
    {
        var options = PostConfigure(CreateGenerator(environmentName));

        Assert.True(options.SecretKey.Length >= 32);
        Assert.True(Validate(options));
    }

    // The key signs the login tokens, so it must stay the same for as long as the app runs.
    [Fact]
    public void PostConfigure_CalledAgain_UsesTheSameKey()
    {
        var generator = CreateGenerator("Development");

        Assert.Equal(PostConfigure(generator).SecretKey, PostConfigure(generator).SecretKey);
    }

    [Fact]
    public void PostConfigure_TwoApps_GetDifferentKeys()
    {
        Assert.NotEqual(
            PostConfigure(CreateGenerator("Development")).SecretKey,
            PostConfigure(CreateGenerator("Development")).SecretKey);
    }

    [Fact]
    public void PostConfigure_KeyAlreadyConfigured_KeepsIt()
    {
        var configured = new string('k', 40);

        Assert.Equal(configured, PostConfigure(CreateGenerator("Development"), configured).SecretKey);
    }

    // Outside Development and tests a missing key must stop the app instead of being made up.
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void PostConfigure_OtherEnvironment_LeavesTheKeyMissing(string environmentName)
    {
        var options = PostConfigure(CreateGenerator(environmentName));

        Assert.Equal(string.Empty, options.SecretKey);
        Assert.False(Validate(options));
    }

    private static bool Validate(JwtOptions options) =>
        Validator.TryValidateObject(
            options,
            new ValidationContext(options),
            null,
            validateAllProperties: true);
}
