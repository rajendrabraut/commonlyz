using System.Data;
using Commonlyz.Core;
using Commonlyz.Core.Data;
using Commonlyz.Modules.UploadCheck.Data;
using Microsoft.EntityFrameworkCore;

namespace Commonlyz.Modules.UploadCheck;

public sealed class UploadCheckService(IDbContextFactory<UploadCheckDb> dbFactory, TimeProvider clock)
{
    public async Task<IReadOnlyList<Video>> ListAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Videos.AsNoTracking().Include(v => v.Ticks)
            .OrderBy(v => v.PublishedUtc != null).ThenByDescending(v => v.Id).Take(200).ToListAsync(ct);
    }

    public async Task<Video> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return AppException.NotFound(await db.Videos.AsNoTracking().Include(v => v.Ticks).FirstOrDefaultAsync(v => v.Id == id, ct), "Video");
    }

    public async Task<int> CreateAsync(string title, string? notes, CancellationToken ct = default)
    {
        var video = new Video
        {
            Title = Text.Required(title, "Title", 200),
            Notes = Text.Optional(notes, "Notes", 2000),
            CreatedUtc = clock.UtcNowSeconds(),
        };
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.Videos.Add(video);
        await db.SaveChangesAsync(ct);
        return video.Id;
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Videos.Where(v => v.Id == id).ExecuteDeleteAsync(ct);
    }

    /// <summary>Ticks or unticks one check. Repeating the same call changes nothing.</summary>
    public Task SetTickAsync(int id, string itemKey, bool ticked, CancellationToken ct = default)
    {
        AppException.ThrowIf(!Checklist.Keys.Contains(itemKey), "Unknown check.");
        return ChangeAsync(id, async (db, video) =>
        {
            AppException.ThrowIf(video.PublishedUtc is not null, "This video is published, so its checks are locked.");
            var tick = await db.Ticks.FindAsync([id, itemKey], ct);
            if (ticked && tick is null)
                db.Ticks.Add(new Tick { VideoId = id, ItemKey = itemKey, TickedUtc = clock.UtcNowSeconds() });
            else if (!ticked && tick is not null)
                db.Ticks.Remove(tick);
        }, ct);
    }

    /// <summary>Marks the video published. Refused until every current check is ticked.</summary>
    public Task PublishAsync(int id, CancellationToken ct = default) => ChangeAsync(id, async (db, video) =>
    {
        if (video.PublishedUtc is not null)
            return;
        var ticked = await db.Ticks.Where(t => t.VideoId == id).Select(t => t.ItemKey).ToListAsync(ct);
        var open = Checklist.Keys.Except(ticked, StringComparer.Ordinal).Count();
        AppException.ThrowIf(open > 0, $"{open} {(open == 1 ? "check is" : "checks are")} still open.");
        video.PublishedUtc = clock.UtcNowSeconds();
    }, ct);

    /// <summary>
    /// Runs one change while holding the video's row lock, so an untick can never slip in between
    /// "all checks are ticked" and "published".
    /// </summary>
    private async Task ChangeAsync(int id, Func<UploadCheckDb, Video, Task> change, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.InTransactionAsync(async () =>
        {
            var video = AppException.NotFound(
                await db.Videos.FromSql($"SELECT * FROM [uploadcheck].[Video] WITH (UPDLOCK) WHERE [Id] = {id}").FirstOrDefaultAsync(ct), "Video");
            await change(db, video);
            await db.SaveChangesAsync(ct);
        }, IsolationLevel.ReadCommitted, ct);
    }
}
