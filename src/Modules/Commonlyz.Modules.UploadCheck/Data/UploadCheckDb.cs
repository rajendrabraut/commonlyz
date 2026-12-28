using Microsoft.EntityFrameworkCore;

namespace Commonlyz.Modules.UploadCheck.Data;

public sealed class Video
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedUtc { get; set; }

    /// <summary>Set once every check is ticked and the video went live; its ticks are then locked.</summary>
    public DateTime? PublishedUtc { get; set; }

    public List<Tick> Ticks { get; set; } = [];
}

public sealed class Tick
{
    public int VideoId { get; set; }
    public required string ItemKey { get; set; }
    public DateTime TickedUtc { get; set; }
}

public sealed class UploadCheckDb(DbContextOptions<UploadCheckDb> options) : DbContext(options)
{
    public DbSet<Video> Videos => Set<Video>();
    public DbSet<Tick> Ticks => Set<Tick>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(UploadCheckModule.Key);

        modelBuilder.Entity<Video>(e =>
        {
            e.ToTable("Video");
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.Property(x => x.CreatedUtc).HasPrecision(0);
            e.Property(x => x.PublishedUtc).HasPrecision(0);
            e.HasMany(x => x.Ticks).WithOne().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Tick>(e =>
        {
            e.ToTable("Tick");
            e.HasKey(x => new { x.VideoId, x.ItemKey });   // one tick per check, even under concurrency
            e.Property(x => x.ItemKey).HasMaxLength(40).IsUnicode(false);
            e.Property(x => x.TickedUtc).HasPrecision(0);
        });
    }
}
