using System.Net;
using Commonlyz.Modules.AppHub;

namespace Commonlyz.Tests.Integration;

[Collection(AppTestGroup.Name)]
public class AppHubPageTests(AppFactory app)
{
    [Fact]
    public async Task Every_app_has_a_page_and_do_not_use_apps_get_no_outside_link()
    {
        var client = await app.SignedInAsync();
        foreach (var entry in Catalog.All)
        {
            var response = await client.GetAsync($"/apps/{entry.Slug}");
            response.StatusCode.ShouldBe(HttpStatusCode.OK, entry.Slug);
            var html = await response.Content.ReadAsStringAsync();
            html.ShouldContain(entry.Source);
            html.Contains($"href=\"{entry.Source}\"", StringComparison.Ordinal)
                .ShouldBe(entry.Verdict != Verdict.DoNotUse, entry.Slug);
        }
    }
}
