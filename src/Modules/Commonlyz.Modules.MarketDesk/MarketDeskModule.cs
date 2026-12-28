using Commonlyz.Core.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Commonlyz.Modules.MarketDesk;

/// <summary>
/// Practice trading on simulated prices. Everything runs in the visitor's browser: the server only
/// hands out the page, so there is no database schema and no outside price feed.
/// </summary>
public sealed class MarketDeskModule : IAppModule
{
    public const string Key = "marketdesk";
    public const string TerminalRoute = "/marketdesk/terminal";

    /// <summary>Only this site's own files may load, nothing may connect out, and only this site may frame the page.</summary>
    internal const string TerminalCsp =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'none'; " +
        "frame-ancestors 'self'; base-uri 'none'; form-action 'none'";

    private static readonly string Terminal = ReadTerminal();

    public ModuleInfo Info { get; } = new(
        Key, "MarketDesk", "TradingView paper trading", "Charts, drawing tools, bar replay and paper trading on simulated prices.",
        "/marketdesk", "activity", ModuleGroup.PersonalTools);

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(TerminalRoute, (HttpContext http) =>
        {
            http.Response.Headers.ContentSecurityPolicy = TerminalCsp;
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            return TypedResults.Content(Terminal, "text/html; charset=utf-8");
        }).RequireAuthorization();

    public Task<IReadOnlyList<ModuleStat>> GetStatsAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ModuleStat>>([new("Practice markets", "4"), new("Prices", "Simulated")]);

    private static string ReadTerminal()
    {
        using var stream = typeof(MarketDeskModule).Assembly.GetManifestResourceStream("terminal.html")
            ?? throw new InvalidOperationException("terminal.html is not embedded in the MarketDesk module.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
