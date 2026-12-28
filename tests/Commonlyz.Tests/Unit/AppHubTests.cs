using Commonlyz.Core;
using Commonlyz.Modules.AppHub;
using Microsoft.Extensions.Configuration;

namespace Commonlyz.Tests.Unit;

public class AppHubTests
{
    private static LaunchLinks Links(string slug, string url) => new(new ConfigurationBuilder()
        .AddInMemoryCollection([new($"AppHub:Urls:{slug}", url)]).Build());

    private static AppEntry First(Verdict verdict) => Catalog.All.First(a => a.Verdict == verdict);

    [Fact]
    public void Every_entry_is_complete_and_has_its_own_address()
    {
        Catalog.All.Select(a => a.Slug).Distinct(StringComparer.OrdinalIgnoreCase).Count().ShouldBe(Catalog.All.Count);
        foreach (var app in Catalog.All)
        {
            app.Slug.ShouldMatch("^[a-z0-9-]+$");
            app.Source.ShouldStartWith("https://github.com/");
            app.Findings.ShouldNotBeEmpty(app.Name);
            (app.BuiltInRoute is not null).ShouldBe(app.Verdict == Verdict.BuiltIn, app.Name);
            app.Steps.Any().ShouldBe(app.Verdict != Verdict.DoNotUse, app.Name);
        }
    }

    [Fact]
    public void A_do_not_use_app_never_gets_a_link_even_when_one_is_configured()
    {
        var app = First(Verdict.DoNotUse);
        Links(app.Slug, "https://apps.example.com").For(app).ShouldBeNull();
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/Windows")]
    [InlineData("/relative")]
    [InlineData("https://user:secret@apps.example.com")]
    public void An_unsafe_address_is_refused(string url)
    {
        var app = First(Verdict.FixFirst);
        Should.Throw<AppException>(() => Links(app.Slug, url).For(app));
    }

    [Fact]
    public void A_link_shows_only_once_the_administrator_sets_it()
    {
        var app = First(Verdict.FixFirst);
        Links("another-app", "https://apps.example.com").For(app).ShouldBeNull();
        Links(app.Slug, "https://apps.example.com/x").For(app).ShouldBe("https://apps.example.com/x");
        Links(app.Slug, " ").For(app).ShouldBeNull();
    }

    [Fact]
    public void Built_in_apps_open_their_own_page()
    {
        var app = First(Verdict.BuiltIn);
        Links(app.Slug, "https://elsewhere.example.com").For(app).ShouldBe(app.BuiltInRoute);
    }
}
