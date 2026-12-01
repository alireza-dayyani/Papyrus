using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Papyrus.Web.Data;

namespace Papyrus.Web.Services;

public static class HttpPipeline
{
    public static WebApplication UsePapyrusMiddleware(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.Use(ProblemDetailsMiddleware);
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseWhen(
                context => context.Request.Path != "/api/health" && context.Request.Path != "/api/ready",
                branch => branch.UseHttpsRedirection());
        }
        app.Use(SecurityHeadersMiddleware);
        app.UseAuthentication();
        app.Use(AutomationTokens.Authenticate);
        app.UseAuthorization();
        app.Use(EditorAccountBindingMiddleware);
        app.UseRateLimiter();
        app.Use(UploadAndBodyLimitsMiddleware);
        app.Use(CsrfValidationMiddleware);
        app.UseAntiforgery();
        app.Use(AutomationAntiforgeryBypassMiddleware);
        return app;
    }

    private static async Task ProblemDetailsMiddleware(HttpContext context, RequestDelegate next)
    {
        try { await next(context); }
        catch (RequestValidationException error) { await error.ToResult().ExecuteAsync(context); }
        catch (ConversionException error)
        {
            await Results.Problem(error.Message, statusCode: error.Status,
                extensions: new Dictionary<string, object?> { ["code"] = error.Code, ["maxBytes"] = error.MaxBytes }).ExecuteAsync(context);
        }
        catch (DbUpdateConcurrencyException)
        {
            await Results.Problem("The document changed. Refresh and retry with its current version.", statusCode: 409).ExecuteAsync(context);
        }
        catch (DbUpdateException error) when (error.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 19 } && error.Entries.Any(entry => entry.Entity is DocumentRevision or OperationReceipt))
        {
            await Results.Problem("A concurrent operation completed first. Retry with the same idempotency key or refresh the document version.", statusCode: 409).ExecuteAsync(context);
        }
        catch (BadHttpRequestException error) when (error.StatusCode is >= 400 and < 500 && !context.Response.HasStarted)
        {
            await Results.Problem(
                error.StatusCode == 413 ? "The request exceeds the current size limit." : "The request is invalid. Check its content type, JSON and required parameters.",
                statusCode: error.StatusCode,
                extensions: new Dictionary<string, object?> { ["code"] = error.StatusCode == 413 ? "request_too_large" : "invalid_request" }).ExecuteAsync(context);
        }
    }

    private static async Task SecurityHeadersMiddleware(HttpContext context, RequestDelegate next)
    {
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.XFrameOptions = "SAMEORIGIN";
        context.Response.Headers["Referrer-Policy"] = "same-origin";
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data:; connect-src 'self'; worker-src 'self' blob:; frame-src 'self' blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'";
        if (context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment() && context.Request.Path.StartsWithSegments("/swagger"))
        {
            context.Response.Headers["Content-Security-Policy"] =
                "default-src 'self'; script-src 'self' 'unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'self'";
        }
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.Headers.CacheControl = "no-store";
        await next(context);
    }

    private static async Task EditorAccountBindingMiddleware(HttpContext context, RequestDelegate next)
    {
        if (!context.Request.Headers.TryGetValue("X-Papyrus-Account", out var accountHeader))
            accountHeader = default;
        if (accountHeader.Count > 0
            && context.User.Identity?.IsAuthenticated == true
            && !string.Equals(accountHeader.ToString(), context.User.Identity.Name, StringComparison.OrdinalIgnoreCase))
        {
            await Results.Problem(
                "The signed-in account changed. Sign in to the original account before saving this document.",
                statusCode: 403,
                extensions: new Dictionary<string, object?> { ["code"] = "account_changed" }).ExecuteAsync(context);
            return;
        }
        await next(context);
    }

    private static async Task UploadAndBodyLimitsMiddleware(HttpContext context, RequestDelegate next)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<BookmarkValuesRequest>() is not null
            || context.GetEndpoint()?.Metadata.GetMetadata<LetterEditorRequest>() is not null)
        {
            var maxBookmarkRequestBytes = context.GetEndpoint()?.Metadata.GetMetadata<LetterEditorRequest>() is not null
                ? LetterEditorEndpoints.MaxEditorBytes + FileLimits.MiB
                : 4L * FileLimits.MiB;
            if (context.Request.ContentLength > maxBookmarkRequestBytes)
            {
                await Results.Problem("The request exceeds this endpoint's body limit.", statusCode: 413).ExecuteAsync(context);
                return;
            }
            var bodyLimit = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (bodyLimit is { IsReadOnly: false })
                bodyLimit.MaxRequestBodySize = maxBookmarkRequestBytes;
        }
        if (context.GetEndpoint()?.Metadata.GetMetadata<UploadPolicyRequest>() is not null)
        {
            var db = context.RequestServices.GetRequiredService<AppDbContext>();
            var cache = context.RequestServices.GetRequiredService<UploadPolicyCache>();
            var policy = await cache.GetAsync(db, context.RequestAborted);
            var maxFileBytes = (long)policy.MaxUploadMiB * FileLimits.MiB;
            context.Items["UploadLimitBytes"] = maxFileBytes;
            var allowance = maxFileBytes + FileLimits.MiB;
            if (context.Request.ContentLength > allowance)
            {
                await Results.Problem(
                    "The upload exceeds the current size limit.",
                    statusCode: 413,
                    extensions: new Dictionary<string, object?> { ["code"] = "upload_too_large", ["maxBytes"] = maxFileBytes }).ExecuteAsync(context);
                return;
            }
            var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (feature is { IsReadOnly: false })
                feature.MaxRequestBodySize = allowance;
        }
        await next(context);
    }

    private static async Task CsrfValidationMiddleware(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Path.StartsWithSegments("/api")
            && !HttpMethods.IsGet(context.Request.Method)
            && !HttpMethods.IsHead(context.Request.Method)
            && !context.User.HasClaim(c => c.Type == AutomationTokens.Claim))
        {
            try { await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context); }
            catch (AntiforgeryValidationException)
            {
                await Results.Problem("Refresh the page and try again.", statusCode: 400).ExecuteAsync(context);
                return;
            }
        }
        await next(context);
    }

    private static async Task AutomationAntiforgeryBypassMiddleware(HttpContext context, RequestDelegate next)
    {
        if (context.User.HasClaim(c => c.Type == AutomationTokens.Claim))
            context.Features.Set<IAntiforgeryValidationFeature>(new TokenAntiforgeryFeature());
        await next(context);
    }
}

public sealed class TokenAntiforgeryFeature : IAntiforgeryValidationFeature
{
    public bool IsValid => true;
    public Exception? Error => null;
}