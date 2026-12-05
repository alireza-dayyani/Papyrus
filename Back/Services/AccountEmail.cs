using Microsoft.AspNetCore.Identity.UI.Services;

namespace Papyrus.Web.Services;

/// <summary>Records outbound account emails for development and automated tests.</summary>
public sealed class AccountEmailOutbox
{
    private readonly List<RecordedEmail> messages = [];
    private readonly Lock gate = new();

    public void Add(string to, string subject, string body)
    {
        lock (gate)
            messages.Add(new RecordedEmail(to, subject, body, DateTimeOffset.UtcNow));
    }

    public IReadOnlyList<RecordedEmail> Snapshot()
    {
        lock (gate)
            return messages.ToArray();
    }

    public void Clear()
    {
        lock (gate)
            messages.Clear();
    }

    public string? LatestBodyFor(string email)
    {
        lock (gate)
            return messages.LastOrDefault(m => string.Equals(m.To, email, StringComparison.OrdinalIgnoreCase))?.Body;
    }
}

public sealed record RecordedEmail(string To, string Subject, string Body, DateTimeOffset SentAt);

public sealed class AccountEmailSender(AccountEmailOutbox outbox, ILogger<AccountEmailSender> logger) : IEmailSender
{
    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        outbox.Add(email, subject, htmlMessage);
        logger.LogInformation("Account email to {Email}: {Subject}", email, subject);
        return Task.CompletedTask;
    }
}