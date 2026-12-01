using Papyrus.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Papyrus.Web.Services;

/// <summary>Caches the global upload policy row; invalidate after admin changes.</summary>
public sealed class UploadPolicyCache
{
    private UploadPolicy? _cached;

    public async Task<UploadPolicy> GetAsync(AppDbContext db, CancellationToken ct = default)
    {
        var snapshot = _cached;
        if (snapshot is not null)
            return snapshot;

        var policy = await db.UploadPolicies.AsNoTracking().SingleAsync(p => p.Id == 1, ct);
        _cached = policy;
        return policy;
    }

    public void Invalidate() => _cached = null;
}