using Commonlyz.Core;
using Commonlyz.Modules.UploadCheck;

namespace Commonlyz.Tests.Integration;

[Collection(AppTestGroup.Name)]
public class UploadCheckTests(AppFactory app)
{
    private UploadCheckService Checks => app.Get<UploadCheckService>();

    private async Task<int> VideoWithAsync(IEnumerable<string> ticked)
    {
        var id = await Checks.CreateAsync("Test video", null);
        foreach (var key in ticked)
            await Checks.SetTickAsync(id, key, true);
        return id;
    }

    [Fact]
    public async Task Publishing_is_refused_while_a_check_is_open()
    {
        var id = await VideoWithAsync(Checklist.Keys.Skip(1));
        (await Should.ThrowAsync<AppException>(() => Checks.PublishAsync(id))).Message.ShouldStartWith("1 check is");
        (await Checks.GetAsync(id)).PublishedUtc.ShouldBeNull();
    }

    [Fact]
    public async Task Publishing_locks_the_checks()
    {
        var id = await VideoWithAsync(Checklist.Keys);
        await Checks.PublishAsync(id);
        await Should.ThrowAsync<AppException>(() => Checks.SetTickAsync(id, Checklist.Keys.First(), false));

        var video = await Checks.GetAsync(id);
        video.PublishedUtc.ShouldNotBeNull();
        video.Ticks.Count.ShouldBe(Checklist.Keys.Count);
    }

    [Fact]
    public async Task Concurrent_ticks_of_one_check_store_one_tick()
    {
        var id = await VideoWithAsync([]);
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Checks.SetTickAsync(id, "own-script", true)));
        (await Checks.GetAsync(id)).Ticks.ShouldHaveSingleItem().ItemKey.ShouldBe("own-script");
    }

    [Fact]
    public async Task An_untick_racing_a_publish_never_leaves_a_published_video_with_an_open_check()
    {
        for (var round = 0; round < 10; round++)
        {
            var id = await VideoWithAsync(Checklist.Keys);
            await Task.WhenAll(
                IgnoreRefusal(() => Checks.PublishAsync(id)),
                IgnoreRefusal(() => Checks.SetTickAsync(id, "own-script", false)));

            var video = await Checks.GetAsync(id);
            if (video.PublishedUtc is not null)
                video.Ticks.Count.ShouldBe(Checklist.Keys.Count);
        }
    }

    [Fact]
    public async Task Unknown_checks_and_missing_videos_are_rejected()
    {
        var id = await VideoWithAsync([]);
        await Should.ThrowAsync<AppException>(() => Checks.SetTickAsync(id, "made-up", true));
        await Should.ThrowAsync<AppException>(() => Checks.SetTickAsync(int.MaxValue, "own-script", true));
        await Should.ThrowAsync<AppException>(() => Checks.CreateAsync("  ", null));
    }

    private static async Task IgnoreRefusal(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (AppException)
        {
            // One of the two must lose; which one is up to timing.
        }
    }
}
