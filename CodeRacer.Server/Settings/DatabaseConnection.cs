namespace CodeRacer.Server.Settings;

/// <summary>Reads the database connection string, which is never stored in the repository.</summary>
public static class DatabaseConnection
{
    public const string ConnectionStringName = "CodeRacer";

    public const string MissingConnectionStringMessage =
        "The database connection string 'ConnectionStrings:CodeRacer' is not set. For local development run "
        + "'dotnet user-secrets set \"ConnectionStrings:CodeRacer\" \"Host=localhost;Port=5432;Database=coderacer;Username=<user>;Password=<password>\" --project CodeRacer.Server'. "
        + "On a server, set the ConnectionStrings__CodeRacer environment variable.";

    /// <summary>Returns the connection string, or throws with instructions when it is missing.</summary>
    public static string GetConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException(MissingConnectionStringMessage)
            : connectionString;
    }
}
