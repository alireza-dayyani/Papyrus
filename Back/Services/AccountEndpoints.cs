using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Papyrus.Web.Services;

public static class AccountEndpoints
{
    public static void MapAccountRoutes(this WebApplication app, IConfiguration configuration)
    {
        var accounts = app.MapGroup("/api/account").WithTags("Accounts");
        accounts.MapGet("/me", async (ClaimsPrincipal principal, UserManager<IdentityUser> users) =>
        {
            var user = await users.GetUserAsync(principal);
            return user is null ? Results.Unauthorized() : Results.Ok(await AccessRoles.AccountAsync(user, users));
        }).RequireAuthorization().Produces<AccountResponse>();

        accounts.MapPost("/register", async (
            Credentials input,
            UserManager<IdentityUser> users,
            SignInManager<IdentityUser> signIn,
            IEmailSender emailSender,
            HttpContext http) =>
        {
            if (!configuration.GetValue("Accounts:AllowRegistration", true))
                return Results.Problem("Registration is disabled by the operator.", statusCode: 403);
            if (!ValidCredentials(input, out var email))
                return Results.Problem("Enter a valid email and a password of 10–128 characters.", statusCode: 400);
            var user = new IdentityUser { UserName = email, Email = email };
            var result = await users.CreateAsync(user, input.Password!);
            if (!result.Succeeded)
                return Results.ValidationProblem(result.Errors.GroupBy(e => e.Code).ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
            var requireConfirmed = configuration.GetValue("Accounts:RequireConfirmedEmail", false);
            if (requireConfirmed)
            {
                await SendConfirmEmailAsync(users, emailSender, user, http);
                return Results.Ok(new AccountResponse(email, false, false, EmailConfirmed: false, RequiresEmailConfirmation: true));
            }
            await signIn.SignInAsync(user, isPersistent: true);
            return Results.Ok(await AccessRoles.AccountAsync(user, users));
        }).RequireRateLimiting("accounts").Produces<AccountResponse>().ProducesValidationProblem();

        accounts.MapPost("/login", async (Credentials input, SignInManager<IdentityUser> signIn, UserManager<IdentityUser> users) =>
        {
            if (input.Email is null || input.Password is null || input.Email.Length > 254 || input.Password.Length > 128)
                return Results.Problem("Email or password is incorrect.", statusCode: 401);
            var email = input.Email.Trim();
            var result = await signIn.PasswordSignInAsync(email, input.Password, isPersistent: true, lockoutOnFailure: true);
            if (!result.Succeeded)
                return Results.Problem(result.IsLockedOut ? "Too many attempts. Try again in 15 minutes." : "Email or password is incorrect.", statusCode: 401);
            var user = await users.FindByEmailAsync(email);
            if (user is null)
                return Results.Problem("Email or password is incorrect.", statusCode: 401);
            if (configuration.GetValue("Accounts:RequireConfirmedEmail", false) && !user.EmailConfirmed)
                return Results.Problem(
                    "Confirm your email before signing in.",
                    statusCode: 403,
                    extensions: new Dictionary<string, object?> { ["code"] = "email_not_confirmed" });
            return Results.Ok(await AccessRoles.AccountAsync(user, users));
        }).RequireRateLimiting("accounts").Produces<AccountResponse>().ProducesProblem(401);

        accounts.MapPost("/logout", async (SignInManager<IdentityUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization().RequireRateLimiting("accounts");

        accounts.MapPost("/forgot-password", async (ForgotPassword input, UserManager<IdentityUser> users, IEmailSender emailSender, HttpContext http) =>
        {
            if (input.Email is null || !new EmailAddressAttribute().IsValid(input.Email))
                return Results.Problem("Enter a valid email address.", statusCode: 400);
            var email = input.Email.Trim();
            var user = await users.FindByEmailAsync(email);
            if (user is not null)
            {
                var token = await users.GeneratePasswordResetTokenAsync(user);
                var link = ResetLink(http, email, token);
                await emailSender.SendEmailAsync(email, "Reset your Papyrus password", $"Reset your password: <a href=\"{link}\">{link}</a>");
            }
            return Results.Ok(new MessageResponse("If that email is registered, password reset instructions were sent."));
        }).RequireRateLimiting("accounts");

        accounts.MapPost("/reset-password", async (ResetPassword input, UserManager<IdentityUser> users) =>
        {
            if (input.Email is null || input.Token is null || input.Password is null
                || input.Email.Length > 254 || input.Password.Length is < 10 or > 128
                || !new EmailAddressAttribute().IsValid(input.Email))
                return Results.Problem("Enter a valid email and a password of 10–128 characters.", statusCode: 400);
            var user = await users.FindByEmailAsync(input.Email.Trim());
            if (user is null)
                return Results.Problem("This reset link is invalid or has expired.", statusCode: 400);
            var result = await users.ResetPasswordAsync(user, input.Token, input.Password);
            if (!result.Succeeded)
                return Results.ValidationProblem(result.Errors.GroupBy(e => e.Code).ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
            return Results.Ok(new MessageResponse("Your password was updated. Sign in with the new password."));
        }).RequireRateLimiting("accounts");

        accounts.MapGet("/confirm-email", async ([FromQuery] string? userId, [FromQuery] string? token, UserManager<IdentityUser> users) =>
        {
            if (userId is null || token is null)
                return Results.Problem("This confirmation link is invalid.", statusCode: 400);
            var user = await users.FindByIdAsync(userId);
            if (user is null)
                return Results.Problem("This confirmation link is invalid.", statusCode: 400);
            var result = await users.ConfirmEmailAsync(user, token);
            return result.Succeeded
                ? Results.Ok(new MessageResponse("Your email address is confirmed. You can sign in now."))
                : Results.Problem("This confirmation link is invalid or has expired.", statusCode: 400);
        }).RequireRateLimiting("accounts");

        accounts.MapPost("/resend-confirmation", async (
            ClaimsPrincipal principal,
            UserManager<IdentityUser> users,
            IEmailSender emailSender,
            HttpContext http) =>
        {
            var user = await users.GetUserAsync(principal);
            if (user is null) return Results.Unauthorized();
            if (user.EmailConfirmed)
                return Results.Ok(new MessageResponse("This email address is already confirmed."));
            await SendConfirmEmailAsync(users, emailSender, user, http);
            return Results.Ok(new MessageResponse("A new confirmation email was sent."));
        }).RequireAuthorization().RequireRateLimiting("accounts");

        if (app.Environment.IsDevelopment() && configuration.GetValue("Accounts:ExposeEmailOutbox", false))
        {
            accounts.MapGet("/email-outbox", (AccountEmailOutbox outbox, HttpContext http) =>
            {
                if (http.Connection.RemoteIpAddress is not { } address || !System.Net.IPAddress.IsLoopback(address))
                    return Results.NotFound();
                http.Response.Headers.CacheControl = "no-store";
                return Results.Ok(outbox.Snapshot());
            }).ExcludeFromDescription();
        }
    }

    private static bool ValidCredentials(Credentials input, out string email)
    {
        email = "";
        if (input.Email is null || input.Email.Length > 254 || !new EmailAddressAttribute().IsValid(input.Email)
            || input.Password is null || input.Password.Length > 128)
            return false;
        email = input.Email.Trim();
        return true;
    }

    private static async Task SendConfirmEmailAsync(UserManager<IdentityUser> users, IEmailSender emailSender, IdentityUser user, HttpContext http)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var link = ConfirmLink(http, user.Id, token);
        await emailSender.SendEmailAsync(user.Email!, "Confirm your Papyrus email", $"Confirm your email: <a href=\"{link}\">{link}</a>");
    }

    private static string PublicBase(HttpContext http)
    {
        var configured = http.RequestServices.GetService<IConfiguration>()?["Accounts:PublicBaseUrl"];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.TrimEnd('/');
        return $"{http.Request.Scheme}://{http.Request.Host}";
    }

    private static string ConfirmLink(HttpContext http, string userId, string token)
        => $"{PublicBase(http)}/#/confirm-email?userId={Uri.EscapeDataString(userId)}&token={Uri.EscapeDataString(token)}";

    private static string ResetLink(HttpContext http, string email, string token)
        => $"{PublicBase(http)}/#/reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
}

public sealed record AccountResponse(
    string Email,
    bool IsAdmin = false,
    bool IsSuperAdmin = false,
    bool EmailConfirmed = true,
    bool RequiresEmailConfirmation = false);

public sealed record Credentials(string? Email, string? Password);
public sealed record ForgotPassword(string? Email);
public sealed record ResetPassword(string? Email, string? Token, string? Password);
public sealed record MessageResponse(string Message);
