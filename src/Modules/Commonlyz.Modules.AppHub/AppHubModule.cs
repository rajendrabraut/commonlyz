using Commonlyz.Core;
using Commonlyz.Core.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Commonlyz.Modules.AppHub;

/// <summary>One page per reviewed outside app: what it is, whether it is safe to use, and a link to your own copy.</summary>
public sealed class AppHubModule : IAppModule
{
    public const string Key = "apphub";

    public ModuleInfo Info { get; } = new(
        Key, "AppHub", "a folder of bookmarks", "Reviewed outside apps, each with its safety verdict, licence and setup steps.",
        "/apps", "grid", ModuleGroup.Team);

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddSingleton<LaunchLinks>();

    public Task<IReadOnlyList<ModuleStat>> GetStatsAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ModuleStat>>([
            new("Reviewed", Format.Number(Catalog.All.Count)),
            new("Not to use", Format.Number(Catalog.All.Count(a => a.Verdict == Verdict.DoNotUse))),
        ]);
}
