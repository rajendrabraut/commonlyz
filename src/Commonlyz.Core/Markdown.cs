using Markdig;
using Markdig.Extensions.GenericAttributes;
using Markdig.Extensions.MediaLinks;
using Markdig.Renderers;
using Microsoft.AspNetCore.Components;

namespace Commonlyz.Core;

/// <summary>
/// Markdown → HTML for user content, safe to show to other users: raw HTML is escaped, HTML attributes cannot be set,
/// and links and images only keep web, mail and same-site addresses.
/// </summary>
public static class Markdown
{
    private static readonly MarkdownPipeline Pipeline = BuildPipeline();

    public static MarkupString Render(string? markdown)
    {
        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer) { LinkRewriter = SafeUrl };
        Pipeline.Setup(renderer);
        renderer.Render(Markdig.Markdown.Parse(markdown ?? "", Pipeline));
        return new(writer.ToString());
    }

    private static MarkdownPipeline BuildPipeline()
    {
        var builder = new MarkdownPipelineBuilder().UseAdvancedExtensions().DisableHtml();
        // {onclick="…"} would set any attribute; the media add-on writes addresses into its tags without escaping them.
        builder.Extensions.RemoveAll(e => e is GenericAttributesExtension or MediaLinkExtension);
        return builder.Build();
    }

    private static string SafeUrl(string url)
    {
        // Browsers ignore control characters and spaces in a scheme, so "java\tscript:" must not pass as a relative address.
        var clean = string.Concat(url.Where(c => c > ' '));
        var colon = clean.IndexOf(':', StringComparison.Ordinal);
        var isRelative = colon < 0 || clean.AsSpan(0, colon).IndexOfAny('/', '?', '#') >= 0;
        return isRelative || clean[..colon].ToLowerInvariant() is "http" or "https" or "mailto" ? url : "#";
    }
}
