using static Papyrus.Web.Services.Ownership;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Papyrus.Web.Data;
using Papyrus.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var dataDirectory = Path.GetFullPath(builder.Configuration["Storage:DataDirectory"] ?? "App_Data", builder.Environment.ContentRootPath);
Directory.CreateDirectory(dataDirectory);
var databaseFile = Path.Combine(dataDirectory, "papyrus.db");
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = FileLimits.MaxRequestBytes);
builder.Services.Configure<IISServerOptions>(o => o.MaxRequestBodySize = FileLimits.MaxRequestBytes);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = (long)FileLimits.MaxUploadMiB * FileLimits.MiB);
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={databaseFile}"));
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys"))).SetApplicationName("Papyrus");
builder.Services.AddIdentity<IdentityUser, IdentityRole>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 10;
    o.Password.RequireNonAlphanumeric = false;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
builder.Services.AddSingleton<AccountEmailOutbox>();
builder.Services.AddTransient<IEmailSender, AccountEmailSender>();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "Papyrus.Session";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromDays(7);
    o.SlidingExpiration = true;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization(o => o.AddPolicy(AccessRoles.Policy, policy => policy.RequireAuthenticatedUser().AddRequirements(new AdministratorRequirement())));
builder.Services.AddScoped<IAuthorizationHandler, AdministratorHandler>();
builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-CSRF-TOKEN";
    o.SuppressReadingTokenFromFormBody = true;
    o.Cookie.Name = "Papyrus.Csrf";
    o.Cookie.SameSite = builder.Environment.IsDevelopment()
        ? SameSiteMode.Lax
        : SameSiteMode.Strict;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.GlobalLimiter = ApiTraffic.Create(builder.Configuration.GetValue("Traffic:AuthenticatedPerMinute", 600), builder.Configuration.GetValue("Traffic:AnonymousPerMinute", 120));
    o.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await Results.Problem("Too many requests. Wait before retrying.", statusCode: 429,
            extensions: new Dictionary<string, object?> { ["code"] = "rate_limited" }).ExecuteAsync(context.HttpContext);
    };
    o.AddPolicy("accounts", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("uploads", context => RateLimitPartition.GetConcurrencyLimiter(
        "document-uploads",
        partition => new ConcurrencyLimiterOptions { PermitLimit = 2, QueueLimit = 0, QueueProcessingOrder = QueueProcessingOrder.OldestFirst }));
});
builder.Services.AddProblemDetails();
builder.Services.AddOptions<ConverterCapacityOptions>().BindConfiguration("Conversion")
    .Validate(o => o.ValidationSlots is >= 1 and <= 16 && o.ConversionSlots is >= 1 and <= 16
        && o.TimeoutSeconds is >= 1 and <= 600 && o.PreflightTimeoutSeconds is >= 1 and <= 600,
        "Converter slot counts must be 1–16 and timeouts must be 1–600 seconds.").ValidateOnStart();
builder.Services.AddSingleton<ConverterCapacity>();
builder.Services.AddSingleton<DocumentConverter>();
builder.Services.AddSingleton<IDocumentProcessor>(sp => sp.GetRequiredService<DocumentConverter>());
builder.Services.AddScoped<LetterComposer>();
builder.Services.AddSingleton<DocumentJobRunner>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DocumentJobRunner>());
if (builder.Environment.IsDevelopment())
    builder.Services.AddHostedService<ViteDevServerHostedService>();
builder.Services.AddSingleton<UploadPolicyCache>();
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Papyrus API";
    document.Info.Version = "v1";
    document.Info.Description = "Private document workspace. Register or log in to obtain a session cookie. Before every mutation, fetch /api/csrf with the same cookie jar and send its token in X-CSRF-TOKEN. Refresh the token after login/logout. Uploads accept multipart/form-data; downloads return file attachments. Documents are private by default; explicit reader/editor grants authorize cookie-session access. Sharing management and complete history remain owner-only; scoped tokens never inherit grants. Explicit /api/admin routes allow live-role-authorized administrators to inspect accounts, read any document by ID, assign administrator roles and change upload limits.";
    return Task.CompletedTask;
}).AddSchemaTransformer((schema, context, _) =>
{
    if (context.JsonTypeInfo.Type == typeof(ReplaceBookmarks))
    {
        schema.Properties!["values"] = new Microsoft.OpenApi.OpenApiSchema
        {
            Type = Microsoft.OpenApi.JsonSchemaType.Object,
            AdditionalProperties = new Microsoft.OpenApi.OpenApiSchema { Type = Microsoft.OpenApi.JsonSchemaType.String },
            MinProperties = 1, MaxProperties = 256,
            Description = "Exact bookmark names mapped to literal text strings; at most 512 KiB of UTF-8 text in total."
        };
        schema.Examples = [System.Text.Json.Nodes.JsonNode.Parse("""{"version":1,"values":{"CustomerName":"علی رضایی","Notes":"First line\nSecond line"}}""")!];
    }
    return Task.CompletedTask;
}));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.MaxDepth = 256);
var app = builder.Build();
// Only explicitly configured infrastructure may supply client/protocol headers.
if (builder.Configuration["Proxy:KnownProxy"] is { Length: > 0 } knownProxy)
{
    var forwarding = new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions
    {
        ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1
    };
    forwarding.KnownProxies.Add(System.Net.IPAddress.Parse(knownProxy));
    app.UseForwardedHeaders(forwarding);
}
// The in-process queue owns this data directory exclusively. A second API process
// must fail before startup recovery can invalidate the first process's running jobs.
using var instanceLease = new FileStream(Path.Combine(dataDirectory, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
using (var scope = app.Services.CreateScope())
    await BootstrapAdministration.InitializeAsync(scope.ServiceProvider, dataDirectory, builder.Configuration);

app.UsePapyrusMiddleware();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "Papyrus API v1");
        o.DocumentTitle = "Papyrus API";
        o.UseRequestInterceptor("function (request) { request.credentials = 'same-origin'; if (['GET', 'HEAD'].includes((request.method || 'GET').toUpperCase())) return request; return fetch('/api/csrf', { credentials: 'same-origin' }).then(function (response) { if (!response.ok) throw new Error('Cannot obtain CSRF token'); return response.json(); }).then(function (data) { request.headers['X-CSRF-TOKEN'] = data.token; return request; }); }");
    });
}
app.MapGet("/api/health", () => TypedResults.Ok(new HealthResponse("ok"))).WithTags("Session");
app.MapGet("/api/ready", async (AppDbContext db, CancellationToken ct) =>
{
    var executable = builder.Configuration["Rust:Executable"] ?? Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "papyrus-cli.exe" : "papyrus-cli");
    try { return await db.Database.CanConnectAsync(ct) && File.Exists(executable) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503); }
    catch (Exception) when (!ct.IsCancellationRequested) { return Results.StatusCode(503); }
}).WithTags("Session");
app.MapGet("/api/csrf", (HttpContext c, IAntiforgery a) => TypedResults.Ok(new CsrfResponse(a.GetAndStoreTokens(c).RequestToken!))).WithTags("Session").WithSummary("Get a CSRF token for the current session");
app.MapAccountRoutes(builder.Configuration);
app.MapDocumentRoutes();
app.MapLibraryRecovery();
app.MapLibrarySearch();
app.MapRevisionRetention();
app.MapCollaboration();
app.MapAdministration();
app.MapTemplates();
app.MapLetterResources();
app.MapLetters();
app.MapLetterEditor();
app.MapDocumentAutomation();
app.MapAutomationTokens();
app.MapDocumentJobs();
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.Run();

public sealed record HealthResponse(string Status);
public sealed record CsrfResponse(string Token);
public partial class Program;
