using System;

/// <summary>
/// Pure C# tracker coordinating clear-delay, wave dispatch, cell visuals, and sweeper lifecycles
/// so listeners know the exact frame all clear presentation animations finish.
/// </summary>
public sealed class GridClearPresentationTracker
{
    private bool _hasPendingDelay;
    private bool _isDispatchingWave;
    private int _activeCellCount;
    private int _activeSweeperCount;
    private bool _hasActiveClearSession;

    public bool IsAnyClearActive =>
        _hasPendingDelay || _isDispatchingWave || _activeCellCount > 0 || _activeSweeperCount > 0;

    public event Action AllClearVisualsCompleted;

    public void BeginDelay()
    {
        _hasActiveClearSession = true;
        _hasPendingDelay = true;
    }

    public void EndDelay()
    {
        _hasPendingDelay = false;
        TryComplete();
    }

    public void BeginWaveDispatch()
    {
        _hasActiveClearSession = true;
        _isDispatchingWave = true;
    }

    public void EndWaveDispatch()
    {
        _isDispatchingWave = false;
        TryComplete();
    }

    public void RegisterCell()
    {
        _hasActiveClearSession = true;
        _activeCellCount++;
    }

    public void CompleteCell()
    {
        if (_activeCellCount > 0)
        {
            _activeCellCount--;
        }
        TryComplete();
    }

    public void RegisterSweeper()
    {
        _hasActiveClearSession = true;
        _activeSweeperCount++;
    }

    public void CompleteSweeper()
    {
        if (_activeSweeperCount > 0)
        {
            _activeSweeperCount--;
        }
        TryComplete();
    }

    public void ClearActiveVisuals()
    {
        _hasPendingDelay = false;
        _isDispatchingWave = false;
        _activeCellCount = 0;
        _activeSweeperCount = 0;
        TryComplete();
    }

    public void Reset()
    {
        _hasPendingDelay = false;
        _isDispatchingWave = false;
        _activeCellCount = 0;
        _activeSweeperCount = 0;
        _hasActiveClearSession = false;
    }

    private void TryComplete()
    {
        if (!_hasActiveClearSession || IsAnyClearActive)
        {
            return;
        }

        _hasActiveClearSession = false;
        AllClearVisualsCompleted?.Invoke();
    }
}
