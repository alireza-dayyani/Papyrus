using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Papyrus.Web.Data;
using Papyrus.Web.Services;

namespace Papyrus.Api.Tests;

internal sealed class AccountIntegrationHost : IAsyncDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private WebApplication app = null!;
  public HttpClient Client { get; private set; } = null!;
    public AccountEmailOutbox Outbox { get; } = new();

    public static async Task<AccountIntegrationHost> CreateAsync(bool requireConfirmedEmail = false)
    {
        var host = new AccountIntegrationHost();
        await host.connection.OpenAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development",
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        // TestServer has no durable user profile key ring. An in-memory provider keeps antiforgery
        // cookies functional without reading or writing the developer's machine-wide key store.
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Accounts:RequireConfirmedEmail"] = requireConfirmedEmail ? "true" : "false",
            ["Accounts:ExposeEmailOutbox"] = "true",
            ["Accounts:PublicBaseUrl"] = "http://localhost",
        });
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(host.connection));
        builder.Services.AddIdentity<IdentityUser, IdentityRole>(o =>
        {
            o.User.RequireUniqueEmail = true;
            o.Password.RequiredLength = 10;
            o.Password.RequireNonAlphanumeric = false;
        }).AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
        builder.Services.AddSingleton(host.Outbox);
        builder.Services.AddSingleton<IEmailSender>(sp => new AccountEmailSender(sp.GetRequiredService<AccountEmailOutbox>(), sp.GetRequiredService<ILogger<AccountEmailSender>>()));
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery(o => o.HeaderName = "X-CSRF-TOKEN");
        builder.Services.AddRateLimiter(o =>
        {
            o.AddPolicy("accounts", _ => RateLimitPartition.GetNoLimiter("accounts"));
        });
        host.app = builder.Build();
        host.app.UseAuthentication();
        host.app.UseAuthorization();
        host.app.UseRateLimiter();
        host.app.UseAntiforgery();
        host.app.MapGet("/api/csrf", (HttpContext c, Microsoft.AspNetCore.Antiforgery.IAntiforgery a) =>
            Results.Ok(new { token = a.GetAndStoreTokens(c).RequestToken }));
        host.app.MapAccountRoutes(host.app.Configuration);
        using (var scope = host.app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureCreatedAsync();
        }
        await host.app.StartAsync();
        host.Client = host.app.GetTestClient();
        return host;
    }

    public async Task<string> CsrfAsync()
    {
        var token = await Client.GetFromJsonAsync<JsonElement>("/api/csrf");
        return token.GetProperty("token").GetString()!;
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await app.DisposeAsync();
        await connection.DisposeAsync();
    }
}
