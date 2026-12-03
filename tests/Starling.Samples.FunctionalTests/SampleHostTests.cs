using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Starling.Samples.FunctionalTests;

public sealed class SampleHostTests
{
    [Fact]
    public async Task Tickets_sample_executes_its_complete_demo_workflow()
    {
        var sampleAssembly = Path.Combine(
            FindRepositoryRoot(),
            "samples",
            "Starling.Samples.Tickets",
            "bin",
            "Release",
            "net10.0",
            "Starling.Samples.Tickets.dll");
        Assert.True(File.Exists(sampleAssembly), $"The tickets sample was not built at '{sampleAssembly}'.");

        using var process = Process.Start(new ProcessStartInfo("dotnet", $"\"{sampleAssembly}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        }) ?? throw new InvalidOperationException("Unable to start the tickets sample.");

        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Equal(0, process.ExitCode);
        var text = await output;
        Assert.True(string.IsNullOrWhiteSpace(await error));
        Assert.Contains("T-100 assigned to", text, StringComparison.Ordinal);
        Assert.Contains("smooth-weighted-round-robin", text, StringComparison.Ordinal);
        Assert.Contains("rendezvous-hash", text, StringComparison.Ordinal);
        Assert.Contains("adaptive-least-load", text, StringComparison.Ordinal);
        Assert.Contains("priority-failover", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retries_sample_reschedules_a_no_target_outcome_and_executes_once_capacity_returns()
    {
        var sampleAssembly = Path.Combine(
            FindRepositoryRoot(),
            "samples",
            "Starling.Samples.Retries",
            "bin",
            "Release",
            "net10.0",
            "Starling.Samples.Retries.dll");
        Assert.True(File.Exists(sampleAssembly), $"The retries sample was not built at '{sampleAssembly}'.");

        using var process = Process.Start(new ProcessStartInfo("dotnet", $"\"{sampleAssembly}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        }) ?? throw new InvalidOperationException("Unable to start the retries sample.");

        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Equal(0, process.ExitCode);
        var text = await output;
        Assert.True(string.IsNullOrWhiteSpace(await error));
        Assert.Contains("queued while no collaborator is available", text, StringComparison.Ordinal);
        Assert.Contains("A collaborator became available.", text, StringComparison.Ordinal);
        Assert.Contains("T-200 assigned to María", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dashboard_sample_serves_a_live_map_after_emitting_traffic()
    {
        using var factory = new WebApplicationFactory<global::Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = true
        });

        var page = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        JsonDocument? snapshot = null;
        while (!timeout.IsCancellationRequested)
        {
            var response = await client.GetAsync("/api/balance-map", timeout.Token);
            response.EnsureSuccessStatusCode();
            var candidate = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));

            if (candidate.RootElement.GetProperty("profiles").GetArrayLength() > 0)
            {
                snapshot = candidate;
                break;
            }

            candidate.Dispose();
            await Task.Delay(TimeSpan.FromMilliseconds(180), timeout.Token);
        }

        var completedSnapshot = snapshot ?? throw new TimeoutException("The dashboard sample did not emit traffic before the timeout.");
        using (completedSnapshot)
        {
            Assert.NotEmpty(completedSnapshot.RootElement.GetProperty("profiles").EnumerateArray());
            Assert.NotEmpty(completedSnapshot.RootElement.GetProperty("events").EnumerateArray());
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Starling.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Unable to locate the Starling repository root.");
    }
}
