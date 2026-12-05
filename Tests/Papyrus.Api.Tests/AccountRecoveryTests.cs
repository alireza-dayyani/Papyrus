using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Papyrus.Api.Tests;

public sealed class AccountRecoveryTests
{
    [Fact]
    public async Task Forgot_and_reset_password_changes_sign_in()
    {
        await using var host = await AccountIntegrationHost.CreateAsync();
        var csrf = await host.CsrfAsync();
        const string email = "writer@example.test";
        const string original = "OriginalPass123";
        const string updated = "UpdatedPass456";
        using (var register = await host.Client.SendAsync(Request("/api/account/register", csrf, new { email, password = original })))
            Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        host.Outbox.Clear();
        using (var forgot = await host.Client.SendAsync(Request("/api/account/forgot-password", csrf, new { email })))
            Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        var body = host.Outbox.LatestBodyFor(email);
        Assert.NotNull(body);
        var token = Regex.Match(body, @"token=([^""&]+)").Groups[1].Value;
        Assert.NotEmpty(Uri.UnescapeDataString(token));
        using (var reset = await host.Client.SendAsync(Request("/api/account/reset-password", csrf, new { email, token = Uri.UnescapeDataString(token), password = updated })))
            Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        using (var oldLogin = await host.Client.SendAsync(Request("/api/account/login", csrf, new { email, password = original })))
            Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        using (var newLogin = await host.Client.SendAsync(Request("/api/account/login", csrf, new { email, password = updated })))
            Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task RequireConfirmedEmail_blocks_login_until_confirmed()
    {
        await using var host = await AccountIntegrationHost.CreateAsync(requireConfirmedEmail: true);
        var csrf = await host.CsrfAsync();
        const string email = "confirm@example.test";
        using (var register = await host.Client.SendAsync(Request("/api/account/register", csrf, new { email, password = "ConfirmPass123" })))
        {
            Assert.Equal(HttpStatusCode.OK, register.StatusCode);
            var payload = await register.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(payload.GetProperty("requiresEmailConfirmation").GetBoolean());
        }
        using (var login = await host.Client.SendAsync(Request("/api/account/login", csrf, new { email, password = "ConfirmPass123" })))
        {
            Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
            var problem = await login.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("email_not_confirmed", problem.GetProperty("code").GetString());
        }
        var body = host.Outbox.LatestBodyFor(email);
        var userId = Regex.Match(body!, @"userId=([^""&]+)").Groups[1].Value;
        var token = Regex.Match(body!, @"token=([^""&]+)").Groups[1].Value;
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync($"/api/account/confirm-email?userId={userId}&token={token}")).StatusCode);
        using (var login = await host.Client.SendAsync(Request("/api/account/login", csrf, new { email, password = "ConfirmPass123" })))
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Unchanged_content_save_skips_version_bump_and_preflight()
    {
        await using var host = await EndpointHost.CreateAsync();
        var path = $"/api/documents/{host.DocumentId}/content";
        const string changed = """{"version":1,"document":{"body":[{"kind":"para","text":"Changed","runs":[]}]}}""";
        var first = await DocumentEndpointTests.Send(host, "PUT", path, changed);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        const string repeat = """{"version":2,"document":{"body":[{"kind":"para","text":"Changed","runs":[]}]}}""";
        var second = await DocumentEndpointTests.Send(host, "PUT", path, repeat);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(1, host.Processor.Calls);
        await host.WithDatabase(async db =>
        {
            var document = await db.Documents.SingleAsync();
            Assert.Equal(2, document.Version);
        });
    }

    private static HttpRequestMessage Request(string path, string csrf, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        return request;
    }
}