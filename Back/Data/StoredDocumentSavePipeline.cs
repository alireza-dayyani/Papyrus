using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Papyrus.Web.Data;

/// <summary>
/// Revision snapshots, library indexing, and retention run in one transaction with document saves.
/// </summary>
internal static class StoredDocumentSavePipeline
{
    public static async Task<int> SaveChangesAsync(
        AppDbContext db,
        Func<CancellationToken, Task<int>> commit,
        CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await Papyrus.Web.Services.LibrarySearch.EnsureAsync(db, cancellationToken);
        db.ChangeTracker.DetectChanges();
        var changed = db.ChangeTracker.Entries<StoredDocument>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .Select(e => e.Entity)
            .ToArray();
        foreach (var entry in db.ChangeTracker.Entries<StoredDocument>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified)
                     .ToArray())
        {
            await CaptureRevisionAsync(db, entry, cancellationToken);
        }
        var saved = await commit(cancellationToken);
        await AfterDocumentsSavedAsync(db, changed, cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return saved;
    }

    private static async Task CaptureRevisionAsync(
        AppDbContext db,
        EntityEntry<StoredDocument> entry,
        CancellationToken ct)
    {
        var document = entry.Entity;
        if (entry.State == EntityState.Modified)
        {
            var previous = entry.OriginalValues;
            var oldVersion = previous.GetValue<long>(nameof(StoredDocument.Version));
            var oldTitle = previous.GetValue<string>(nameof(StoredDocument.Title)) ?? "";
            var oldContent = previous.GetValue<byte[]>(nameof(StoredDocument.Content)) ?? [];
            if (oldVersion != document.Version
                && !await HasRevisionAsync(db, document.Id, oldVersion, ct)
                && (!SameBytes(oldContent, document.Content) || oldTitle != document.Title))
            {
                db.DocumentRevisions.Add(new DocumentRevision
                {
                    DocumentId = document.Id,
                    Version = oldVersion,
                    Title = oldTitle,
                    Content = oldContent.ToArray(),
                    CreatedAt = previous.GetValue<long>(nameof(StoredDocument.UpdatedAt)),
                });
            }
        }
        if (!await HasRevisionAsync(db, document.Id, document.Version, ct)
            && !await RedundantRevisionAsync(db, document, ct))
        {
            db.DocumentRevisions.Add(new DocumentRevision
            {
                DocumentId = document.Id,
                Version = document.Version,
                Title = document.Title,
                Content = document.Content.ToArray(),
                CreatedAt = document.UpdatedAt,
            });
        }
    }

    private static async Task AfterDocumentsSavedAsync(
        AppDbContext db,
        StoredDocument[] changed,
        CancellationToken ct)
    {
        foreach (var document in changed)
        {
            await Papyrus.Web.Services.LibrarySearch.IndexAsync(db, document, ct);
            var policy = await db.RetentionPolicies.AsNoTracking()
                .SingleOrDefaultAsync(p => p.OwnerId == document.OwnerId && p.Enabled, ct);
            if (policy is not null)
            {
                await Papyrus.Web.Services.RevisionRetention
                    .Eligible(db, document.OwnerId, policy, document.Id)
                    .ExecuteDeleteAsync(ct);
            }
        }
    }

    private static Task<bool> HasRevisionAsync(AppDbContext db, Guid documentId, long version, CancellationToken ct)
        => db.DocumentRevisions.Local.Any(r => r.DocumentId == documentId && r.Version == version)
            ? Task.FromResult(true)
            : db.DocumentRevisions.AnyAsync(r => r.DocumentId == documentId && r.Version == version, ct);

    private static async Task<bool> RedundantRevisionAsync(AppDbContext db, StoredDocument document, CancellationToken ct)
    {
        var latest = await db.DocumentRevisions.AsNoTracking()
            .Where(r => r.DocumentId == document.Id)
            .OrderByDescending(r => r.Version)
            .FirstOrDefaultAsync(ct);
        return latest is not null
            && latest.Title == document.Title
            && SameBytes(latest.Content, document.Content);
    }

    private static bool SameBytes(byte[] left, byte[] right) => left.AsSpan().SequenceEqual(right);
}