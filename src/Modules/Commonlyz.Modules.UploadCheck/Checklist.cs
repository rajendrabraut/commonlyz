using System.Collections.Frozen;

namespace Commonlyz.Modules.UploadCheck;

/// <param name="Key">Stable identifier stored with each tick. Never reuse or rename one.</param>
public sealed record CheckItem(string Key, string Text);

public sealed record CheckSection(string Title, IReadOnlyList<CheckItem> Items);

/// <summary>
/// The pre-upload checks for a video, adapted from YT-Channel-Saver (MIT, see THIRD-PARTY-NOTICES.md).
/// </summary>
public static class Checklist
{
    public static readonly IReadOnlyList<CheckSection> Sections =
    [
        new("Originality",
        [
            new("own-script", "The script is my own research, angle and wording, not a reworded summary."),
            new("differs", "Topic and structure both differ from my last three videos."),
            new("adds-value", "It adds something of mine: an explanation, comparison, example or opinion."),
            new("own-visuals", "All clips, music and images are mine or licensed."),
            new("no-loops", "No long stretch repeats the same visual under narration."),
            new("stands-alone", "It would still be worth watching if I read the script myself."),
        ]),
        new("Facts and sources",
        [
            new("claims-checked", "I checked every number and claim against a source."),
            new("sources-listed", "Sources are in the description, and on screen for key claims."),
            new("uncertainty", "Uncertain claims are worded as uncertain."),
            new("no-invention", "No invented quotes, experts or stories are shown as real."),
        ]),
        new("AI use and disclosure",
        [
            new("ai-label", "The altered or synthetic content setting is on if a voice, face or scene could pass as real."),
            new("ai-honest", "I am not hiding how the video was made."),
            new("one-voice", "The channel uses one consistent narrator voice that I control."),
        ]),
        new("Audio and edit",
        [
            new("listened", "I listened to the whole narration once."),
            new("spelling", "Captions and on-screen text are spelled correctly."),
            new("loudness", "Loudness is consistent and I kept the music and effects licences."),
        ]),
        new("Policy and copyright",
        [
            new("not-misleading", "The title and thumbnail promise only what the video delivers."),
            new("own-thumbnail", "The thumbnail has no copyrighted characters or logos."),
            new("no-trademarks", "No third-party character or brand is the main subject without a clear reason."),
            new("not-advice", "Medical and safety topics are framed as information, not advice."),
        ]),
        new("Packaging",
        [
            new("own-description", "The description was written for this video."),
            new("audience", "The audience setting (made for kids or not) is correct."),
        ]),
    ];

    /// <summary>Whole-channel checks to repeat monthly. Guidance only: they are not tied to one video.</summary>
    public static readonly IReadOnlyList<string> Monthly =
    [
        "Look for copyright claims, notices and limited-ads labels in YouTube Studio.",
        "Open the five newest videos back to back: do they feel distinct?",
        "Re-read YouTube's current policies on inauthentic and synthetic content.",
        "Keep scripts, sources and project files so you can show how each video was made.",
    ];

    public static readonly FrozenSet<string> Keys =
        Sections.SelectMany(s => s.Items).Select(i => i.Key).ToFrozenSet(StringComparer.Ordinal);
}
