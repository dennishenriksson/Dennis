using System.Diagnostics;
using Microsoft.Data.SqlClient;

namespace Dennis.EndToEndTests;

/// <summary>
/// Starts the real Dennis.Web application on Kestrel against a disposable LocalDB
/// database, for browser-based end-to-end tests.
/// </summary>
public class DennisAppFixture : IAsyncLifetime
{
    private readonly string _databaseName = $"Dennis.E2E.{Guid.NewGuid():N}";
    private Process? _process;

    public const string OwnerEmail = "owner@e2e.local";
    public const string OwnerPassword = "OwnerE2e!Passw0rd1";

    public string BaseUrl { get; } = "http://127.0.0.1:5987";

    public string ConnectionString =>
        $"Server=(localdb)\\MSSQLLocalDB;Database={_databaseName};Trusted_Connection=True;MultipleActiveResultSets=true";

    public async Task InitializeAsync()
    {
        var webProject = FindWebProjectPath();
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            ArgumentList = { "run", "--project", webProject, "--no-build", "--urls", BaseUrl },
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        startInfo.Environment["ConnectionStrings__DefaultConnection"] = ConnectionString;
        startInfo.Environment["Portal__OwnerEmail"] = OwnerEmail;
        startInfo.Environment["Portal__OwnerBootstrapPassword"] = OwnerPassword;
        startInfo.Environment["Portal__PublicBaseUrl"] = BaseUrl;
        startInfo.Environment["FamilyAI__UseMockChat"] = "true";
        startInfo.Environment["RateLimits__AuthPermitLimit"] = "1000";

        _process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start Dennis.Web");

        using var http = new HttpClient();
        var deadline = DateTime.UtcNow.AddSeconds(90);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var response = await http.GetAsync($"{BaseUrl}/health");
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // Not up yet.
            }

            if (_process.HasExited)
            {
                var output = await _process.StandardOutput.ReadToEndAsync();
                var error = await _process.StandardError.ReadToEndAsync();
                throw new InvalidOperationException($"Dennis.Web exited early.\n{output}\n{error}");
            }

            await Task.Delay(500);
        }

        throw new TimeoutException("Dennis.Web did not become healthy in time.");
    }

    public async Task DisposeAsync()
    {
        if (_process is { HasExited: false })
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync();
        }

        _process?.Dispose();

        await DropDatabaseAsync();
    }

    private async Task DropDatabaseAsync()
    {
        try
        {
            await using var connection = new SqlConnection(
                "Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True");
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                $"IF DB_ID('{_databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}]; END";
            await command.ExecuteNonQueryAsync();
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private static string FindWebProjectPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Dennis.slnx")))
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            throw new InvalidOperationException("Could not locate the solution root.");
        }

        return Path.Combine(dir.FullName, "src", "Dennis.Web");
    }
}
