using Commonlyz.Core;

namespace Commonlyz.Tests.Unit;

public class CoreTests
{
    [Theory]
    [InlineData("12", 1200)]
    [InlineData("12.5", 1250)]
    [InlineData("12.50", 1250)]
    [InlineData("-3.10", -310)]
    [InlineData("1,234.56", 123456)]
    public void TryParseMoney_parses_to_minor_units(string text, long expected)
    {
        Format.TryParseMoney(text, out var minor).ShouldBeTrue();
        minor.ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.234")]   // sub-cent amounts are rejected, not rounded
    public void TryParseMoney_rejects_invalid(string text) => Format.TryParseMoney(text, out _).ShouldBeFalse();

    [Fact]
    public void Money_formats_sign_and_cents() => Format.Money(-123456, "EUR").ShouldBe("-1,234.56 EUR");

    [Theory]
    [InlineData("=SUM(A1:A9)", "'=SUM(A1:A9)")]   // formula injection neutralised
    [InlineData("@cmd", "'@cmd")]
    [InlineData("-3.5", "-3.5")]                   // negative numbers stay numbers
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    public void Csv_escapes_safely(string input, string expected) => Csv.Escape(input).ShouldBe(expected);

    [Theory]
    [InlineData("docs", null)]
    [InlineData("q3-report", null)]
    [InlineData("ab", "Must be")]
    [InlineData("-docs", "Use only")]
    [InlineData("api", "reserved")]
    [InlineData("login", "reserved")]
    public void ValidateSlug(string slug, string? errorContains)
    {
        var error = Text.ValidateSlug(slug);
        if (errorContains is null)
            error.ShouldBeNull();
        else
            error.ShouldNotBeNull().ShouldContain(errorContains);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("ftp://example.com")]
    [InlineData("https://user:pass@example.com")]
    [InlineData("example.com")]
    public void HttpUrl_rejects_unsafe(string url) => Should.Throw<AppException>(() => Text.HttpUrl(url));

    [Fact]
    public void HttpUrl_returns_canonical_form() => Text.HttpUrl("HTTPS://Example.COM").ShouldBe("https://example.com/");

    [Fact]
    public void RandomToken_is_url_safe_and_unique()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => Text.RandomToken()).ToList();
        tokens.Distinct().Count().ShouldBe(100);
        tokens.ShouldAllBe(t => t.Length == 43 && !t.Contains('+') && !t.Contains('/') && !t.Contains('='));
    }

    [Fact]
    public void Markdown_escapes_raw_html()
    {
        var html = Markdown.Render("**hi** <script>alert(1)</script>").Value;
        html.ShouldContain("<strong>hi</strong>");
        html.ShouldNotContain("<script>");
    }

    [Theory]
    [InlineData("# Title {onclick=\"alert(1)\"}", "<h1")]
    [InlineData("[a](https://example.com){onmouseover=\"alert(1)\"}", "<a")]
    [InlineData("![a](</x\" onerror=\"alert(1).mp4>)", "<img")]
    [InlineData("[a](https://example.com/\"onclick=\"alert(1))", "<a")]
    public void Markdown_cannot_set_html_attributes(string markdown, string tag)
    {
        // Text may keep the characters; no tag may carry an event handler.
        var html = Markdown.Render(markdown).Value;
        html.ShouldContain(tag);
        System.Text.RegularExpressions.Regex.IsMatch(html, "<[^>]*\\son\\w+=\"").ShouldBeFalse(html);
    }

    [Theory]
    [InlineData("[a](javascript:alert(1))")]
    [InlineData("[a](JavaScript:alert(1))")]
    [InlineData("[a](java&#115;cript:alert(1))")]
    [InlineData("[a](<java&#9;script:alert(1)>)")]
    [InlineData("[a](<&#1;javascript:alert(1)>)")]
    [InlineData("[a](vbscript:x)")]
    [InlineData("[a](data:text/html,x)")]
    [InlineData("<javascript:alert(1)>")]
    [InlineData("[a][r]\n\n[r]: javascript:alert(1)")]
    [InlineData("![a](javascript:alert(1))")]
    [InlineData("![a](javascript:alert(1).mp4)")]
    public void Markdown_drops_unsafe_addresses(string markdown)
    {
        var html = Markdown.Render(markdown).Value;
        System.Text.RegularExpressions.Regex.Matches(html, "(?:href|src)=\"([^\"]*)\"").Select(m => m.Groups[1].Value).ShouldBe(["#"]);
    }

    [Theory]
    [InlineData("[a](https://example.com/x?a=1:2)", "href=\"https://example.com/x?a=1:2\"")]
    [InlineData("[a](/wiki/5)", "href=\"/wiki/5\"")]
    [InlineData("[a](page?t=10:30)", "href=\"page?t=10:30\"")]
    [InlineData("[a](#part)", "href=\"#part\"")]
    [InlineData("[a](mailto:a@example.com)", "href=\"mailto:a@example.com\"")]
    [InlineData("www.example.com", "href=\"http://www.example.com\"")]
    [InlineData("![a](https://example.com/a.png)", "src=\"https://example.com/a.png\"")]
    [InlineData("# My title", "id=\"my-title\"")]
    [InlineData("- [x] done", "checked=\"checked\"")]
    [InlineData("|a|\n|-:|\n|1|", "text-align: right;")]
    [InlineData("x[^1]\n\n[^1]: note", "href=\"#fn:1\"")]
    public void Markdown_keeps_normal_formatting(string markdown, string expected) =>
        Markdown.Render(markdown).Value.ShouldContain(expected);
}
