using System.Collections.Frozen;

namespace Commonlyz.Modules.AppHub;

public enum Verdict
{
    /// <summary>Its idea or code is already part of Commonlyz.</summary>
    BuiltIn,

    /// <summary>Fine to open where its makers host it, or to run separately. Its code stays out of this product.</summary>
    LinkOnly,

    /// <summary>No sign of malice, but the listed problems must be fixed before anyone relies on it.</summary>
    FixFirst,

    /// <summary>Not trustworthy, or not allowed here. Never gets an Open button.</summary>
    DoNotUse,
}

/// <param name="Slug">Address of its page and name of its <c>AppHub:Urls</c> setting.</param>
/// <param name="Commit">The version that was read. A newer version has not been reviewed.</param>
/// <param name="BuiltInRoute">The Commonlyz page that replaces it, for <see cref="Verdict.BuiltIn"/>.</param>
public sealed record AppEntry(
    string Slug,
    string Name,
    string Kind,
    string Platforms,
    string Licence,
    string Commit,
    string Source,
    Verdict Verdict,
    string Summary,
    string Reason,
    IReadOnlyList<string> Findings,
    IReadOnlyList<string> Steps,
    string? BuiltInRoute = null);

/// <summary>The reviewed apps. A page here never downloads or runs anything from them.</summary>
public static class Catalog
{
    public const string ReviewedOn = "23 December 2026";

    public static IReadOnlyList<AppEntry> All { get; } =
    [
        new("opentick", "OpenTick", "Web app", "Any browser", "MIT", "5ca2a77", "https://github.com/RitOnchain/opentick",
            Verdict.BuiltIn, "Trading charts with a practice account.",
            "Its browser files were safe once fixed, so they are now the MarketDesk app.",
            ["Market orders filled at the last price instead of paying the spread.",
             "Settings saved in the browser were used without being checked.",
             "It connected to a cryptocurrency exchange from every visitor's browser."],
            ["Buys now fill at the ask and sells at the bid, for every kind of order.",
             "Saved settings and drawings are checked before use.",
             "All outside connections are gone. Prices are simulated and the page cannot connect anywhere."],
            "/marketdesk"),

        new("yt-channel-saver", "YT Channel Saver", "Checklist", "Any browser", "MIT", "284c613", "https://github.com/generalizingai/YT-Channel-Saver",
            Verdict.BuiltIn, "Checks to run before publishing a video.",
            "It is a written guide with no program in it. The UploadCheck app turns the idea into a checklist you can tick off.",
            ["No security problems found."],
            ["Each video has its own list, and it can only be marked as published when every check is done."],
            "/uploadcheck"),

        new("pascal-editor", "Pascal Editor", "Web app", "Linux container; any browser", "MIT code, but many assets have no licence", "297a880", "https://github.com/pascalorg/editor",
            Verdict.FixFirst, "A 3D editor for designing buildings.",
            "The code is well defended. The blockers are pictures, sounds and models without a licence, and add-ons that nobody has reviewed.",
            ["High (legal): its own notes say most sounds, 3D items and icons have no recorded licence and must not be redistributed.",
             "Medium: nine add-ons load by default from outside repositories, and one also runs on the server.",
             "Medium: it loads files from three outside hosts unless told otherwise.",
             "One shared password for everyone, with no separate accounts."],
            ["Run it as its own container on its own subdomain, never inside a Commonlyz page.",
             "Remove or review the nine add-ons and replace the unlicensed assets.",
             "Set a long random PASCAL_ADMIN_PASSWORD and host the decoder files yourself.",
             "Never turn on PASCAL_SERVER_SCRIPT_COMPILE or PASCAL_BLENDER on a server."]),

        new("vibe-trading", "Vibe-Trading", "Web app", "Linux container; any browser", "MIT", "5dc5c03", "https://github.com/HKUDS/Vibe-Trading",
            Verdict.FixFirst, "An AI assistant for researching and back-testing trading ideas.",
            "Usable by one owner for research only. It can place real orders if it is given broker keys, and there is no single switch that turns that off.",
            ["High behind a proxy: without API_AUTH_KEY, a badly set up proxy makes every visitor the operator.",
             "High for teams: one shared key, no users or roles.",
             "Medium: it runs code written by the AI, with the network open.",
             "Seven of its 751 packages have known vulnerabilities."],
            ["Never enter a broker or exchange key.",
             "Always set a long API_AUTH_KEY, and set VIBE_TRADING_TRUST_DOCKER_LOOPBACK=0.",
             "Leave the shell tools off, and keep the container away from your internal network.",
             "Give the link to its one owner only."]),

        new("flowsint", "Flowsint", "Web app", "Linux containers; any browser", "Apache-2.0; needs a GPL database", "351dffa", "https://github.com/flowsint/flowsint",
            Verdict.DoNotUse, "Maps connections between people, domains and accounts from public sources.",
            "Not safe as shipped. It looks up real people through outside services, so it also needs a lawful reason and privacy advice first.",
            ["High: two containers can control Docker, so a break-in to either could take over the whole machine.",
             "High: anyone who can reach it can register, and there is no setting to stop that.",
             "Medium: its port scanner accepts internal addresses.",
             "A known high-severity flaw in its web framework can be reached from the login form."],
            []),

        new("worldmonitor", "World Monitor", "Website", "Any browser", "AGPL-3.0, not allowed in this product", "4d48782", "https://github.com/koala73/worldmonitor",
            Verdict.LinkOnly, "A live map of world events and news.",
            "Its licence could require publishing this whole product's code, so none of its code is used. Opening the makers' own site is fine.",
            ["The free plan is for personal evaluation. Work use needs a plan or written permission.",
             "Its setup guide suggests piping a download straight into a shell. Do not do that."],
            ["Open the official site from the source page below."]),

        new("genoffice", "GenOffice", "Desktop app", "Windows, macOS, Linux", "Apache-2.0", "bf8a650", "https://github.com/genspark-ai/genoffice",
            Verdict.FixFirst, "A desktop office suite with an AI assistant.",
            "It already runs on Windows, but opening a harmful Word file can run code inside the app. Wait for a fix, or open only files you made yourself.",
            ["High: web content hidden in a .docx file runs when the document is opened, and may be able to read local files.",
             "Medium: Windows updates may not check who published them.",
             "Medium: a crafted spreadsheet can crash it or use up all memory.",
             "Official builds send usage statistics by default."],
            ["Do not open documents from people you do not know in it.",
             "Leave its local MCP server off, which is the default.",
             "Turn off usage statistics in its settings."]),

        new("ai-motion-studio", "AI Motion Studio", "Toolkit", "Systems with a Unix shell", "MIT for its own files; the tools it installs vary", "749a2ed", "https://github.com/gmidave/ai-motion-studio",
            Verdict.DoNotUse, "Scripts that set up tools for making AI motion videos.",
            "It is an installer for other people's programs rather than an app, and it does not pin what it downloads.",
            ["It installs whatever version is newest that day, so a hijacked package would run at once.",
             "It loads web scripts without checking that they are unchanged.",
             "Some of the tools it installs are GPL or for non-commercial use only."],
            []),

        new("madify", "Madify", "Desktop app", "Windows", "None for the app; MIT for the published source", "a9e3032, 06d542e", "https://github.com/madriztra/Madify",
            Verdict.DoNotUse, "A lightweight web browser written in Rust.",
            "No theft of passwords was found, but nothing proves that the installer was made from the published source.",
            ["High: updates are not signed, so whoever controls the download could run anything on your PC.",
             "High: browser extensions are installed without checking their signature.",
             "The app has no licence, so it cannot be copied or shared."],
            []),

        new("compositor", "Compositor", "Desktop app", "macOS 26 on Apple silicon only", "MIT", "56447ac", "https://github.com/robbietilton/Compositor",
            Verdict.FixFirst, "A layered image editor in the style of Photoshop.",
            "Well made, but there is no official Windows version. It is built on Apple-only graphics, so Windows needs a rewrite, not a recompile.",
            ["Medium (legal): two data files were measured from Adobe Camera Raw. Leave them out of any copy.",
             "Low: a crafted Photoshop file can crash it."],
            ["On a Mac, use the official release. Its updates are signed.",
             "On Windows, see Composa. The other port, CompositorWindows, was only checked briefly and is much harder to build."]),

        new("composa", "Composa", "Desktop app", "Windows, Linux", "MIT, plus a few files under MPL-2.0 or used by permission", "86529d3", "https://github.com/dvdstelt/Composa",
            Verdict.FixFirst, "The Windows version of Compositor, a layered image editor.",
            "The best starting point for Compositor on Windows, but opening a harmful project or image file can crash it or worse.",
            ["High: a crafted project file can make it read an image with the wrong size, which can corrupt memory.",
             "High: file types it does not know go to ImageMagick without limits on size or format.",
             "Medium: crafted Photoshop, GIMP and project files can use up all memory or crash it.",
             "Medium: updates are not signed, and it starts helper programs by name only."],
            ["A copy with the high and medium problems in opening files fixed is in your own GitHub (rajendrabraut/Composa, branch agent/security-fixes). It is not released yet.",
             "In the original, do not open project or image files from people you do not know, and leave its AI control feature off.",
             "Get written permission for the files used by permission before sharing a changed copy."]),

        new("hex", "Hex", "Desktop app", "Windows, macOS, Linux", "MIT", "707a636", "https://github.com/anomalyco/hex",
            Verdict.LinkOnly, "Turns speech into text on your own computer.",
            "It already has a Windows version, its updates and downloads are checked, and no tracking was found.",
            ["Low: a bundled script engine has known memory bugs, but it only runs your own settings file.",
             "16 of its 996 packages have known vulnerabilities; the ones traced are not used in a risky way."],
            ["Install the official Windows release.",
             "It can use the microphone and record the screen and meetings, so tell people before you record them."]),

        new("anarlog", "Anarlog", "Desktop app", "Windows (beta), macOS, Linux (beta)", "MIT, except its enterprise folder", "887a0b1", "https://github.com/fastrepl/anarlog",
            Verdict.FixFirst, "Records meetings and writes notes from them.",
            "It already has a Windows version, but it sends usage data by default and does not check its downloads strongly enough.",
            ["Medium: usage analytics and crash reports are on by default.",
             "Medium: speech models are checked with a weak checksum that a forged file could pass.",
             "Low: its local transcription service has no password, so any program on the PC can use it.",
             "86 of its 3,776 packages have known vulnerabilities, the most of any app here."],
            ["Turn off analytics and crash reports in its settings first.",
             "Tell people before you record them."]),

        new("concat", "Concat", "Desktop app", "Windows, macOS, Linux", "AGPL-3.0 or its own licence, not allowed in this product", "08b59d7", "https://github.com/jub0t/Concat",
            Verdict.FixFirst, "A video editor.",
            "It already has a Windows version. None of its code is used here because of its licence, and two problems should be fixed before you rely on it.",
            ["Medium: opening a project someone sent you can make Windows offer your sign-in to a server they chose.",
             "Medium: updates are not signed, so a hijacked release could run anything.",
             "The Windows installer is not signed."],
            ["Open only projects you made yourself.",
             "Download updates by hand from its release page."]),

        new("edithere", "EditHere", "Desktop app", "Windows, macOS (preview), Linux (preview)", "Noncommercial use only", "6e31af2", "https://github.com/Inginnng/EditHere",
            Verdict.LinkOnly, "Mark up images and videos, then hand the notes to a coding assistant.",
            "No confirmed security problem was found, but business use needs a written licence from its author, so none of its code is used here.",
            ["It checks for updates at startup, including with two servers in China.",
             "12 of its 351 packages have known vulnerabilities."],
            ["For personal use, install the official Windows release.",
             "For work, get a written licence first."]),
    ];

    private static readonly FrozenDictionary<string, AppEntry> BySlug = All.ToFrozenDictionary(a => a.Slug, StringComparer.OrdinalIgnoreCase);

    public static AppEntry? Find(string? slug) => slug is null ? null : BySlug.GetValueOrDefault(slug);
}
