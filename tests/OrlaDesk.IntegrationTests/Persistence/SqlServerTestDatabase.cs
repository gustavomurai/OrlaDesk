using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrlaDesk.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace OrlaDesk.IntegrationTests.Persistence;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SqlServerPhysicalCollection
{
    public const string Name = "SQL Server physical";
}

internal sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SqlServerTestDatabase.ConnectionVariable)))
        {
            Skip = $"Set {SqlServerTestDatabase.ConnectionVariable} to run physical SQL Server tests.";
        }
    }
}

internal sealed class SqlServerTestDatabase : IAsyncDisposable
{
    internal const string ConnectionVariable = "ORLADESK_SQLSERVER_TEST_CONNECTION";
    private const string AuthorizedServer = @".\SQLEXPRESS";
    private const string DatabasePrefix = "OrlaDesk_Test_";

    private readonly string _masterConnection;
    private readonly string _testConnection;
    private readonly ITestOutputHelper _output;
    private Guid? _ownership;

    private SqlServerTestDatabase(ITestOutputHelper output)
    {
        _output = output;
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable));
        if (!string.Equals(connection.DataSource, AuthorizedServer, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(connection.InitialCatalog, "master", StringComparison.OrdinalIgnoreCase)
            || !connection.IntegratedSecurity
            || (connection.Encrypt != SqlConnectionEncryptOption.Mandatory
                && connection.Encrypt != SqlConnectionEncryptOption.Strict)
            || !string.IsNullOrEmpty(connection.AttachDBFilename)
            || !string.IsNullOrEmpty(connection.FailoverPartner)
            || connection.UserInstance)
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} must target {AuthorizedServer}/master with integrated security and encryption.");
        }

        connection.Pooling = false;
        _masterConnection = connection.ConnectionString;
        Name = DatabasePrefix + Guid.NewGuid().ToString("N");
        connection.InitialCatalog = Name;
        _testConnection = connection.ConnectionString;
    }

    internal string Name { get; }
    internal string ConnectionString => _testConnection;

    internal static async Task<SqlServerTestDatabase> CreateAsync(ITestOutputHelper output, string? targetMigration = null)
    {
        var database = new SqlServerTestDatabase(output);
        try
        {
            await database.CreateAndConfigureAsync();
            await using var context = database.CreateContext();
            await context.Database.MigrateAsync(targetMigration);
            return database;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    internal OrlaDeskDbContext CreateContext(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<OrlaDeskDbContext>().UseSqlServer(_testConnection)
            .AddInterceptors(interceptors).Options);

    private async Task CreateAndConfigureAsync()
    {
        ValidateName();
        await using var master = await OpenValidatedMasterAsync();
        await using var identity = master.CreateCommand();
        identity.CommandText = "SELECT service_broker_guid FROM sys.databases WHERE name = @name";
        identity.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = Name;
        if (await identity.ExecuteScalarAsync() is not null)
        {
            throw new InvalidOperationException($"The test database {Name} already exists.");
        }

        await using var create = master.CreateCommand();
        create.CommandText = $"CREATE DATABASE [{Name}]";
        _output.WriteLine($"Creating database: {Name}");
        await create.ExecuteNonQueryAsync();
        _ownership = await identity.ExecuteScalarAsync() as Guid?;
        if (_ownership is null || _ownership == Guid.Empty)
        {
            throw new InvalidOperationException($"Could not verify ownership of test database {Name}.");
        }

        _output.WriteLine($"Created database: {Name}");

        await using var configure = master.CreateCommand();
        configure.CommandText = $"""
            IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = @name AND service_broker_guid = @ownership)
                THROW 50001, 'Test database ownership could not be confirmed.', 1;
            ALTER DATABASE [{Name}] SET AUTO_CLOSE OFF;
            """;
        configure.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = Name;
        configure.Parameters.Add("@ownership", SqlDbType.UniqueIdentifier).Value = _ownership.Value;
        await configure.ExecuteNonQueryAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_ownership is not Guid ownership)
        {
            return;
        }

        ValidateName();
        await using var master = await OpenValidatedMasterAsync();
        await using var drop = master.CreateCommand();
        drop.CommandText = $"""
            IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = @name AND service_broker_guid = @ownership)
                THROW 50001, 'Test database ownership could not be confirmed.', 1;
            DROP DATABASE [{Name}];
            SELECT CASE WHEN DB_ID(@name) IS NULL THEN 1 ELSE 0 END;
            """;
        drop.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = Name;
        drop.Parameters.Add("@ownership", SqlDbType.UniqueIdentifier).Value = ownership;
        if (!Equals(await drop.ExecuteScalarAsync(), 1))
        {
            throw new InvalidOperationException($"Could not verify cleanup of test database {Name}.");
        }

        _ownership = null;
        _output.WriteLine($"Removed database: {Name}");
    }

    private async Task<SqlConnection> OpenValidatedMasterAsync()
    {
        var connection = new SqlConnection(_masterConnection);
        try
        {
            await connection.OpenAsync();
            await using var verify = connection.CreateCommand();
            verify.CommandText = """
                SELECT CONVERT(nvarchar(128), SERVERPROPERTY('MachineName')),
                       CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')),
                       CONVERT(int, SERVERPROPERTY('EngineEdition')),
                       DB_NAME()
                """;
            await using var result = await verify.ExecuteReaderAsync();
            if (!await result.ReadAsync()
                || !string.Equals(result.GetString(0), Environment.MachineName, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(result.GetString(1), "SQLEXPRESS", StringComparison.OrdinalIgnoreCase)
                || result.GetInt32(2) != 4
                || result.GetString(3) != "master")
            {
                throw new InvalidOperationException("The SQL Server connection did not resolve to the authorized local Express instance.");
            }

            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private void ValidateName()
    {
        if (!Name.StartsWith(DatabasePrefix, StringComparison.Ordinal)
            || !Guid.TryParseExact(Name.AsSpan(DatabasePrefix.Length), "N", out var id)
            || id == Guid.Empty)
        {
            throw new InvalidOperationException("Invalid isolated SQL Server test database name.");
        }
    }
}
