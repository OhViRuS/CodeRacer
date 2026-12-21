using CodeRacer.Server.Settings;
using Microsoft.Extensions.Configuration;

namespace CodeRacer.Server.Tests.Unit;

public class DatabaseConnectionTests
{
    private static IConfiguration CreateConfiguration(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{DatabaseConnection.ConnectionStringName}"] = connectionString
            })
            .Build();

    [Fact]
    public void GetConnectionString_Configured_ReturnsIt()
    {
        const string connectionString = "Host=db;Database=coderacer;Username=app";

        Assert.Equal(connectionString, DatabaseConnection.GetConnectionString(CreateConfiguration(connectionString)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetConnectionString_Missing_ExplainsHowToSetIt(string? connectionString)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => DatabaseConnection.GetConnectionString(CreateConfiguration(connectionString)));

        Assert.Contains("dotnet user-secrets set \"ConnectionStrings:CodeRacer\"", exception.Message);
        Assert.Contains("ConnectionStrings__CodeRacer", exception.Message);
    }
}
