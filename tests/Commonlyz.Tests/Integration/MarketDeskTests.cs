using System.Net;
using System.Text.RegularExpressions;
using Commonlyz.Modules.MarketDesk;

namespace Commonlyz.Tests.Integration;

[Collection(AppTestGroup.Name)]
public partial class MarketDeskTests(AppFactory app)
{
    [Fact]
    public async Task Terminal_requires_sign_in()
    {
        var response = await app.Anonymous().GetAsync(MarketDeskModule.TerminalRoute);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldContain("/login");
    }

    [Fact]
    public async Task Terminal_is_locked_down_by_its_content_security_policy()
    {
        var response = await (await app.SignedInAsync()).GetAsync(MarketDeskModule.TerminalRoute);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var policy = response.Headers.GetValues("Content-Security-Policy").Single();
        policy.ShouldBe("default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'none'; " +
            "frame-ancestors 'self'; base-uri 'none'; form-action 'none'");
    }

    [Fact]
    public async Task Terminal_has_nothing_its_policy_would_block_and_its_files_are_served()
    {
        var client = await app.SignedInAsync();
        var html = await client.GetStringAsync(MarketDeskModule.TerminalRoute);

        InlineCode().IsMatch(html).ShouldBeFalse();
        var files = LocalFile().Matches(html).Select(m => m.Groups[1].Value).ToList();
        files.Count.ShouldBe(3);
        foreach (var file in files)
        {
            file.ShouldStartWith("/_content/Commonlyz.Modules.MarketDesk/");
            (await client.GetAsync(file)).StatusCode.ShouldBe(HttpStatusCode.OK, file);
        }
    }

    [GeneratedRegex("""<script(?![^>]*\ssrc=)|<style|\sstyle=|\son[a-z]+=""", RegexOptions.IgnoreCase)]
    private static partial Regex InlineCode();

    [GeneratedRegex("""<(?:script|link)[^>]*?(?:src|href)="([^"]+)"[^>]*>""")]
    private static partial Regex LocalFile();
}
