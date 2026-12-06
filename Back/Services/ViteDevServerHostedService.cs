using System.Diagnostics;

namespace Papyrus.Web.Services;

/// <summary>Starts the Vue/Vite workspace in Development after the API is listening.</summary>
public sealed class ViteDevServerHostedService(
    IHostEnvironment environment,
    IHostApplicationLifetime lifetime,
    IConfiguration configuration,
    ILogger<ViteDevServerHostedService> logger) : IHostedService
{
    private const string DevUiUrl = "http://127.0.0.1:5173/";
    private Process? process;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return Task.CompletedTask;

        lifetime.ApplicationStarted.Register(() => _ = StartDevUiAsync());
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (process is { HasExited: false })
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch (Exception error)
        {
            logger.LogDebug(error, "Stopping the Vite dev server failed.");
        }
        finally
        {
            process?.Dispose();
            process = null;
        }

        return Task.CompletedTask;
    }

    private async Task StartDevUiAsync()
    {
        var frontRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "Front"));
        if (!File.Exists(Path.Combine(frontRoot, "package.json")))
        {
            logger.LogWarning("Front/package.json was not found; skipping the Vite dev server.");
            return;
        }

        var apiUrl = configuration["Dev:ApiUrl"] ?? "http://127.0.0.1:5080";
        if (!await WaitForApiAsync(apiUrl))
        {
            logger.LogError(
                "The API did not respond at {ApiUrl}. Sign-in and /api/csrf need the API running (dotnet run --project Back/Papyrus.Api.csproj).",
                apiUrl);
            return;
        }

        if (await IsDevUiRunningAsync())
        {
            if (await IsDevUiProxyHealthyAsync())
            {
                logger.LogInformation(
                    "Vite is already serving {DevUiUrl}. API proxy target: {ApiUrl}",
                    DevUiUrl,
                    apiUrl);
                return;
            }

            logger.LogError(
                "Port 5173 is in use but /api/health via the Vite proxy failed. Stop the other process on 5173, then restart the API so Vite can proxy to {ApiUrl}. Sign-in will not work until the proxy reaches the API.",
                apiUrl);
            return;
        }

        var (command, arguments) = NpmDevCommand();
        process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = command,
                Arguments = arguments,
                WorkingDirectory = frontRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            },
            EnableRaisingEvents = true,
        };
        process.StartInfo.Environment["PAPYRUS_API_URL"] = apiUrl.TrimEnd('/');
        process.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
                logger.LogInformation("[vite] {Line}", e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
                logger.LogWarning("[vite] {Line}", e.Data);
        };

        if (!process.Start())
        {
            logger.LogError("Could not start npm run dev in {FrontRoot}.", frontRoot);
            return;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (await WaitForDevUiAsync())
            logger.LogInformation("Papyrus workspace UI: {DevUiUrl} (API: {ApiUrl})", DevUiUrl, apiUrl);
        else
            logger.LogWarning(
                "Vite did not respond on port 5173 within 90s. Start manually: npm run dev --prefix Front");
    }

    private async Task<bool> WaitForApiAsync(string apiUrl)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        for (var attempt = 0; attempt < 60; attempt++)
        {
            try
            {
                using var response = await client.GetAsync($"{apiUrl.TrimEnd('/')}/api/health");
                if (response.IsSuccessStatusCode)
                    return true;
            }
            catch (HttpRequestException)
            {
                /* API is still binding. */
            }

            await Task.Delay(500);
        }

        return false;
    }

    private static async Task<bool> IsDevUiRunningAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            using var response = await client.GetAsync(DevUiUrl);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private static async Task<bool> IsDevUiProxyHealthyAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            using var response = await client.GetAsync($"{DevUiUrl.TrimEnd('/')}/api/health");
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private static async Task<bool> WaitForDevUiAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        for (var attempt = 0; attempt < 180; attempt++)
        {
            try
            {
                using var response = await client.GetAsync(DevUiUrl);
                if (response.IsSuccessStatusCode)
                    return true;
            }
            catch (HttpRequestException)
            {
                /* Vite is still starting. */
            }

            await Task.Delay(500);
        }

        return false;
    }

    private static (string Command, string Arguments) NpmDevCommand()
    {
        if (OperatingSystem.IsWindows())
            return (Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", "/d /s /c \"npm run dev\"");
        return ("npm", "run dev");
    }
}