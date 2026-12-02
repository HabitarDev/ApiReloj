using Models.WebApi;
using Service.BackfillServicess;
using WebApplication1.Workers;
using Xunit;

namespace Service.Tests;

public class BackfillCatchUpTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SplitWindows_CapsAtMaxWindowsInsteadOfFailing()
    {
        var oldest = Now.AddYears(-4);

        var windows = BackfillPollMantenimientoService.SplitWindows(oldest, Now, TimeSpan.FromDays(1), 31);

        Assert.Equal(31, windows.Count);
        Assert.Equal(oldest, windows[0].StartUtc);
        Assert.Equal(oldest.AddDays(31), windows[^1].EndUtc);
        Assert.True(windows[^1].EndUtc < Now);
        // Consecutive, no gaps or overlaps.
        for (var i = 1; i < windows.Count; i++)
        {
            Assert.Equal(windows[i - 1].EndUtc, windows[i].StartUtc);
        }
    }

    [Fact]
    public void SplitWindows_SmallGapEndsExactlyAtNow()
    {
        var windows = BackfillPollMantenimientoService.SplitWindows(Now.AddHours(-30), Now, TimeSpan.FromDays(1), 31);

        Assert.Equal(2, windows.Count);
        Assert.Equal(Now, windows[^1].EndUtc);
    }

    [Fact]
    public void Defaults_ImportHistoryGradually()
    {
        var options = new BackfillPollingOptions();

        Assert.Equal(31, options.MaxWindowsPerRun);
        Assert.Equal(1440, options.CatchUpWindowMinutes);
        Assert.Equal(60, options.CatchUpIntervalSeconds);
        Assert.Equal(30, options.WindowMinutes);
    }

    [Fact]
    public void Worker_DetectsPendingBacklog()
    {
        var pending = new BackfillPollRunResultDto
        {
            Clocks = [new BackfillPollClockResultDto { RelojId = "r", Status = "ok", Note = BackfillPollNotes.CatchUpPending }]
        };
        var done = new BackfillPollRunResultDto
        {
            Clocks = [new BackfillPollClockResultDto { RelojId = "r", Status = "ok" }]
        };

        Assert.True(BackfillPollWorker.HasPendingBacklog(pending));
        Assert.False(BackfillPollWorker.HasPendingBacklog(done));
        Assert.False(BackfillPollWorker.HasPendingBacklog(null));
    }
}
