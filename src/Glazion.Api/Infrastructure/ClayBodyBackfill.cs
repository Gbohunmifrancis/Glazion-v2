using Glazion.Api.Contracts;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Indexing;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Api.Infrastructure;

/// <summary>
/// Records the clay body on images that were captured before it was collected. Each changed image gets a new
/// SourceVersion and, when approved, an index sync, which refreshes the vector metadata without a new embedding.
/// </summary>
public static class ClayBodyBackfill
{
    private const int ChunkSize = 500;

    public static async Task<SetClayBodyResponse> ApplyAsync(GlazionDbContext db, string clayBody, IReadOnlyList<Guid>? imageIds, Guid? importBatchId, bool onlyIfMissing, CancellationToken cancellationToken)
    {
        var query = db.ImageAssets.AsQueryable();
        if (imageIds is { Count: > 0 }) query = query.Where(x => imageIds.Contains(x.Id));
        else if (importBatchId is { } batchId) query = query.Where(x => x.ImportRecord != null && x.ImportRecord.BatchId == batchId);
        else throw ApiProblems.Validation("imageIds", "Give imageIds or an importBatchId.");

        var ids = await query.OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(cancellationToken);
        int updated = 0, reindexed = 0;
        foreach (var chunk in ids.Chunk(ChunkSize))
        {
            var assets = await db.ImageAssets.Where(x => chunk.Contains(x.Id)).ToListAsync(cancellationToken);
            foreach (var asset in assets)
            {
                if (asset.ClayBody == clayBody || (onlyIfMissing && asset.ClayBody is not null)) continue;
                asset.ClayBody = clayBody;
                asset.SourceVersion++;
                asset.UpdatedAt = DateTimeOffset.UtcNow;
                asset.ConcurrencyStamp = Guid.NewGuid();
                updated++;
                if (asset.ApprovalStatus == ApprovalStatus.Approved)
                {
                    await IndexJobs.EnqueueUpsertAsync(db, asset.Id, cancellationToken);
                    reindexed++;
                }
            }
            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }
        return new SetClayBodyResponse(clayBody, ids.Count, updated, reindexed);
    }
}
