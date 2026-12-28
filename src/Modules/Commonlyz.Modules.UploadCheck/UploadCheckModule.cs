using Commonlyz.Core;
using Commonlyz.Core.Data;
using Commonlyz.Core.Modules;
using Commonlyz.Modules.UploadCheck.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Commonlyz.Modules.UploadCheck;

public sealed class UploadCheckModule : IAppModule
{
    public const string Key = "uploadcheck";

    public ModuleInfo Info { get; } = new(
        Key, "UploadCheck", "a paper checklist", "Pre-upload checks that keep videos original, honest and policy-safe.",
        "/uploadcheck", "check", ModuleGroup.Workflows);

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<UploadCheckDb>(Key);
        services.AddSingleton<UploadCheckService>();
    }

    public async Task<IReadOnlyList<ModuleStat>> GetStatsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var db = await services.GetRequiredService<IDbContextFactory<UploadCheckDb>>().CreateDbContextAsync(cancellationToken);
        var open = await db.Videos.CountAsync(v => v.PublishedUtc == null, cancellationToken);
        var published = await db.Videos.CountAsync(v => v.PublishedUtc != null, cancellationToken);
        return [new("In progress", Format.Number(open)), new("Published", Format.Number(published))];
    }
}
