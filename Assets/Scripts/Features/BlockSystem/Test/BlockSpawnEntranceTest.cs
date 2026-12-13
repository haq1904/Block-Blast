using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class BlockSpawnEntranceTest
{
    private GameObject blockObject;
    private BlockController controller;

    [SetUp]
    public void SetUp()
    {
        blockObject = new GameObject("BlockSpawnEntranceTest");
        controller = blockObject.AddComponent<BlockController>();
    }

    [TearDown]
    public void TearDown()
    {
        if (blockObject != null)
        {
            UnityEngine.Object.DestroyImmediate(blockObject);
        }
    }

    [Test]
    public void Setup_WithSpawnEntrance_LocksInputUntilViewCompletion()
    {
        Action completion = null;
        int receivedSlot = -1;
        Vector3 receivedTrayPosition = Vector3.zero;

        controller.OnSpawnEntranceRequested += (slotIndex, trayPosition, onComplete) =>
        {
            receivedSlot = slotIndex;
            receivedTrayPosition = trayPosition;
            completion = onComplete;
        };

        Vector3 trayPosition = new Vector3(2f, -1f, -4f);
        controller.Setup(CreateBlockModel(), trayPosition, 2, playSpawnEntrance: true);

        Assert.IsFalse(controller.IsInteractionEnabled);
        Assert.AreEqual(2, receivedSlot);
        Assert.AreEqual(trayPosition, receivedTrayPosition);
        Assert.IsNotNull(completion);

        completion.Invoke();

        Assert.IsTrue(controller.IsInteractionEnabled);
    }

    [Test]
    public void Setup_WithSpawnEntranceAndNoViewSubscriber_FailsSafeToEnabledInput()
    {
        controller.Setup(CreateBlockModel(), Vector3.zero, 0, playSpawnEntrance: true);

        Assert.IsTrue(controller.IsInteractionEnabled);
    }

    [Test]
    public void Setup_WithoutSpawnEntrance_EnablesInputWithoutRequest()
    {
        bool receivedRequest = false;
        controller.OnSpawnEntranceRequested += (_, _, _) => receivedRequest = true;

        controller.Setup(CreateBlockModel(), Vector3.zero, 1);

        Assert.IsTrue(controller.IsInteractionEnabled);
        Assert.IsFalse(receivedRequest);
    }

    [Test]
    public void Setup_MultipleBatchesWithSpawnEntrance_ConsistentlyLocksAndUnlocksInput()
    {
        int requestCount = 0;
        Action lastCompletion = null;

        controller.OnSpawnEntranceRequested += (_, _, onComplete) =>
        {
            requestCount++;
            lastCompletion = onComplete;
        };

        // First batch
        controller.Setup(CreateBlockModel(), Vector3.zero, 0, playSpawnEntrance: true);
        Assert.AreEqual(1, requestCount);
        Assert.IsFalse(controller.IsInteractionEnabled);
        lastCompletion?.Invoke();
        Assert.IsTrue(controller.IsInteractionEnabled);

        // Subsequent batch (e.g. after clearing tray or revive)
        controller.Setup(CreateBlockModel(), Vector3.right, 1, playSpawnEntrance: true);
        Assert.AreEqual(2, requestCount);
        Assert.IsFalse(controller.IsInteractionEnabled);
        lastCompletion?.Invoke();
        Assert.IsTrue(controller.IsInteractionEnabled);
    }

    [Test]
    public void SpawnEntranceOrder_UsesCenterThenLeftThenRight()
    {
        MethodInfo orderMethod = typeof(BlockView).GetMethod(
            "GetSpawnEntranceOrder",
            BindingFlags.Static | BindingFlags.NonPublic);

        Assert.IsNotNull(orderMethod);
        Assert.AreEqual(0, orderMethod.Invoke(null, new object[] { 2 }));
        Assert.AreEqual(1, orderMethod.Invoke(null, new object[] { 0 }));
        Assert.AreEqual(2, orderMethod.Invoke(null, new object[] { 1 }));
    }

    [Test]
    public void ApplyThemeReskin_WithHandler_LocksUntilComplete_AndSwapsEachCell()
    {
        controller.Setup(CreateMultiCellModel(), Vector3.zero, 0);
        Assert.IsTrue(controller.IsInteractionEnabled);

        Action<int> capturedSwapCell = null;
        Action capturedComplete = null;
        int rebuiltCellIndex = -1;

        controller.OnSingleCellRebuilt += (idx, _, _, _, _) => rebuiltCellIndex = idx;
        controller.OnThemeReskinRequested += (_, _, _, _, swapCell, _, complete) =>
        {
            capturedSwapCell = swapCell;
            capturedComplete = complete;
        };

        var transition = ScriptableObject.CreateInstance<ThemeTransitionSO>();
        try
        {
            bool reskinDone = false;
            controller.ApplyThemeReskin(CreateMultiCellModel(), transition, null, 0, () => reskinDone = true);

            Assert.IsFalse(controller.IsInteractionEnabled, "Interaction must stay locked during theme reskin.");
            Assert.IsNotNull(capturedSwapCell);
            Assert.IsNotNull(capturedComplete);

            capturedSwapCell.Invoke(1);
            Assert.AreEqual(1, rebuiltCellIndex, "Single-cell rebuild event must forward exact cell index.");

            capturedComplete.Invoke();
            Assert.IsTrue(controller.IsInteractionEnabled, "Interaction must unlock once reskin finishes.");
            Assert.IsTrue(reskinDone);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(transition);
        }
    }

    [Test]
    public void ApplyThemeReskin_WithoutTransition_RebuildsSynchronouslyAndUnlocks()
    {
        controller.Setup(CreateMultiCellModel(), Vector3.zero, 0);

        bool rebuiltAll = false;
        controller.OnCellsRebuilt += (_, _, _, _) => rebuiltAll = true;

        bool reskinDone = false;
        controller.ApplyThemeReskin(CreateMultiCellModel(), transition: null, animation: null, orderIndex: 0, onComplete: () => reskinDone = true);

        Assert.IsTrue(rebuiltAll);
        Assert.IsTrue(reskinDone);
        Assert.IsTrue(controller.IsInteractionEnabled);
    }

    private static BlockModel CreateBlockModel()
    {
        return new BlockModel(new List<(int x, int y)>
        {
            (0, 0)
        });
    }

    private static BlockModel CreateMultiCellModel()
    {
        return new BlockModel(new List<(int x, int y)>
        {
            (0, 0),
            (1, 0)
        });
    }
}
