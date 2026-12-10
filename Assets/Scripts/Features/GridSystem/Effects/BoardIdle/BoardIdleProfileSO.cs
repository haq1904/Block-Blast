using UnityEngine;

/// <summary>
/// Theme-level ScriptableObject configuring all idle board animations for one BlockTypeSO.
/// </summary>
[CreateAssetMenu(fileName = "NewBoardIdleProfile", menuName = "Block Blast/Effects/Grid/Board Idle/Board Idle Profile")]
public class BoardIdleProfileSO : ScriptableObject
{
    [Header("1. Micro-Fidget Loop (1-2 Random Cells)")]
    [Tooltip("Min/max interval in seconds between individual ambient micro-fidgets.")]
    public Vector2 microFidgetIntervalRange = new Vector2(1.6f, 2.8f);

    [Tooltip("Min/max number of random idle cells triggered per micro-fidget tick.")]
    public Vector2Int cellsPerMicroFidgetRange = new Vector2Int(1, 2);

    [Min(0.1f)]
    [Tooltip("Minimum cooldown in seconds before the same cell can participate in another one-shot idle.")]
    public float perCellCooldown = 2.4f;

    [Tooltip("Weighted pool of quick single-cell idle animations (Peek & Look, Tiny Hop, Soft Breath/Creak, Quick Shiver).")]
    public WeightedBoardIdleEntry[] microFidgetPool;

    [Header("2. Sleepy Long-Idle")]
    [Min(1f)]
    [Tooltip("Seconds without player interaction before sleepy nod animations can trigger.")]
    public float sleepInactivityThreshold = 6.5f;

    [Range(0f, 1f)]
    [Tooltip("Probability of picking from sleepyIdlePool instead of microFidgetPool while player is inactive.")]
    public float sleepReplaceMicroChance = 0.55f;

    [Tooltip("Weighted pool of sleepy idle animations (e.g., Sleepy Nod).")]
    public WeightedBoardIdleEntry[] sleepyIdlePool;

    [Header("3. Neighbor Pair Interaction (Twin Glance)")]
    [Tooltip("Min/max interval in seconds between adjacent pair glance/hop interactions.")]
    public Vector2 twinGlanceIntervalRange = new Vector2(4.2f, 6.8f);

    [Tooltip("Paired neighbor animation played on two adjacent occupied idle cells.")]
    public TwinGlanceBoardIdleSO twinGlanceAnimation;

    [Header("4. Lazy Mexican Wave")]
    [Min(1f)]
    [Tooltip("Seconds without player interaction before a diagonal wave sweeps the board.")]
    public float waveInactivityThreshold = 5.5f;

    [Min(1f)]
    [Tooltip("Cooldown in seconds between repeated lazy waves during long inactivity.")]
    public float waveRepeatInterval = 7.0f;

    [Tooltip("Diagonal board-wide wave animation asset.")]
    public LazyWaveBoardIdleSO lazyWaveAnimation;

    [Header("5. Follow Dragged Piece")]
    [Tooltip("Controls gentle tilt tracking toward an actively dragged tray block.")]
    public FollowDragIdleSettings followDrag = new FollowDragIdleSettings();

    [Header("Safety & Stress Rules")]
    [Min(0f)]
    [Tooltip("Seconds after placing a block before newly placed cells may trigger idle animations.")]
    public float postPlacementLockDuration = 0.35f;

    [Min(0f)]
    [Tooltip("Short cooldown after a cell leaves pre-clear preview before idle animations resume.")]
    public float postPreClearCooldown = 0.15f;

    [Tooltip("If true, suppresses sleepy nods and lazy waves while grid is in stress state.")]
    public bool suppressSleepAndWaveDuringStress = true;

    /// <summary>
    /// Two-pass zero-GC weighted selection across valid pool entries.
    /// </summary>
    public static BoardIdleAnimationSO PickWeighted(WeightedBoardIdleEntry[] pool)
    {
        if (pool == null || pool.Length == 0) return null;

        int totalWeight = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            WeightedBoardIdleEntry entry = pool[i];
            if (entry != null && entry.animation != null && entry.weight > 0)
            {
                totalWeight += entry.weight;
            }
        }

        if (totalWeight <= 0) return null;

        int roll = UnityEngine.Random.Range(0, totalWeight);
        int accumulated = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            WeightedBoardIdleEntry entry = pool[i];
            if (entry == null || entry.animation == null || entry.weight <= 0) continue;

            accumulated += entry.weight;
            if (roll < accumulated)
            {
                return entry.animation;
            }
        }

        return null;
    }
}
