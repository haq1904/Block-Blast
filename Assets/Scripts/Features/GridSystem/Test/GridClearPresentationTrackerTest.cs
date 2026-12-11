using NUnit.Framework;

[TestFixture]
public sealed class GridClearPresentationTrackerTest
{
    [Test]
    public void AllClearVisualsCompleted_FiresOnlyAfterDelayWaveCellsAndSweepersAllFinish()
    {
        var tracker = new GridClearPresentationTracker();
        int completedCount = 0;
        tracker.AllClearVisualsCompleted += () => completedCount++;

        tracker.BeginDelay();
        Assert.IsTrue(tracker.IsAnyClearActive);

        tracker.BeginWaveDispatch();
        tracker.RegisterSweeper();
        tracker.RegisterCell();
        tracker.RegisterCell();
        tracker.EndWaveDispatch();
        tracker.EndDelay();

        Assert.AreEqual(0, completedCount, "Must not complete while cells and sweeper are still active.");

        tracker.CompleteCell();
        tracker.CompleteCell();
        Assert.AreEqual(0, completedCount, "Must not complete while sweeper is still exiting.");

        tracker.CompleteSweeper();
        Assert.AreEqual(1, completedCount);
        Assert.IsFalse(tracker.IsAnyClearActive);
    }

    [Test]
    public void ClearActiveVisuals_CompletesActiveSessionOnce()
    {
        var tracker = new GridClearPresentationTracker();
        int completedCount = 0;
        tracker.AllClearVisualsCompleted += () => completedCount++;

        tracker.BeginDelay();
        tracker.RegisterCell();
        tracker.ClearActiveVisuals();

        Assert.AreEqual(1, completedCount);
        Assert.IsFalse(tracker.IsAnyClearActive);

        tracker.ClearActiveVisuals();
        Assert.AreEqual(1, completedCount, "Clearing when idle must not fire duplicate event.");
    }
}
