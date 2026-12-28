using Commonlyz.Core;
using Microsoft.Extensions.Configuration;

namespace Commonlyz.Modules.AppHub;

/// <summary>Where the administrator runs an app, from <c>AppHub:Urls:&lt;slug&gt;</c>.</summary>
public sealed class LaunchLinks(IConfiguration configuration)
{
    /// <summary>
    /// The address to open, or null when none is set. An app marked <see cref="Verdict.DoNotUse"/> never gets one,
    /// whatever the settings say. A setting that is not an http(s) address throws <see cref="AppException"/>.
    /// </summary>
    public string? For(AppEntry app)
    {
        if (app.BuiltInRoute is not null) return app.BuiltInRoute;
        if (app.Verdict == Verdict.DoNotUse) return null;
        var value = configuration[SettingName(app)];
        return string.IsNullOrWhiteSpace(value) ? null : Text.HttpUrl(value, SettingName(app));
    }

    public static string SettingName(AppEntry app) => $"AppHub:Urls:{app.Slug}";
}
