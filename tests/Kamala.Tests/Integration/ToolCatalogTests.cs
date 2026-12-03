extern alias web;

using ToolCatalog = web::Kamala.Web.Models.ToolCatalog;

namespace Kamala.Tests.Integration;

/// <summary>
/// The web tool pages disable themselves when /v1/capabilities says their engine is missing (tool.js).
/// Every tool must therefore name a capability key the API actually reports, or it would never be usable.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ToolCatalogTests(ApiFactory api)
{
    [Fact]
    public async Task Every_tool_requires_a_capability_the_api_reports()
    {
        var caps = await api.CapabilitiesAsync();
        var known = new HashSet<string>(StringComparer.Ordinal) { "imageEditing", "aiUpscale" };
        foreach (var c in caps.GetProperty("conversions").EnumerateArray())
            known.Add($"{c.GetProperty("from").GetString()}>{c.GetProperty("to").GetString()}");

        // Guard the guard: the flag names must exist in the response as booleans.
        caps.GetProperty("imageEditing").ValueKind.ShouldBeOneOf(System.Text.Json.JsonValueKind.True, System.Text.Json.JsonValueKind.False);
        caps.GetProperty("aiUpscale").ValueKind.ShouldBeOneOf(System.Text.Json.JsonValueKind.True, System.Text.Json.JsonValueKind.False);

        foreach (var tool in ToolCatalog.All)
            known.ShouldContain(tool.Requires, $"Tool '{tool.Slug}' requires unknown capability '{tool.Requires}'.");
    }
}
