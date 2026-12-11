using System.Collections.Generic;
using BlockBlast.Features.ScoreSystem;
using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization.Test
{
    [TestFixture]
    public class WorldVisualManagerTest
    {
        private GameObject _holderGo;
        private WorldVisualManager _visualManager;
        private FakeReactor _reactor;

        [SetUp]
        public void SetUp()
        {
            _holderGo = new GameObject("VisualManagerHolder");
            _visualManager = _holderGo.AddComponent<WorldVisualManager>();
            _reactor = new FakeReactor();
        }

        [TearDown]
        public void TearDown()
        {
            DG.Tweening.DOTween.KillAll();
            if (_holderGo != null)
            {
                Object.DestroyImmediate(_holderGo);
            }
        }

        [Test]
        public void IsReadyFor_None_ReturnsTrue()
        {
            Assert.IsTrue(_visualManager.IsReadyFor(WorldContentPresentation.None));
        }

        [Test]
        public void IsReadyFor_WorldAndPlay_WithoutScoreView_ReturnsFalse()
        {
            Assert.IsFalse(_visualManager.IsReadyFor(WorldContentPresentation.WorldAndPlay));
        }

        [Test]
        public void IsReadyFor_WorldAndPlay_WithReadyScoreView_ReturnsTrue()
        {
            var scoreView = CreateScoreView(_holderGo);
            _visualManager.ConfigureForTest(scoreView: scoreView);

            Assert.IsTrue(_visualManager.IsReadyFor(WorldContentPresentation.WorldAndPlay));
        }

        [Test]
        public void ScoreSnapshot_AndScoreChanged_DelegateToScoreView()
        {
            var scoreView = CreateScoreView(_holderGo);
            _visualManager.ConfigureForTest(scoreView: scoreView);

            var snapshot = new WorldScoreSnapshot(100, 500);
            _visualManager.ApplyScoreSnapshot(snapshot);
            Assert.AreEqual("100", scoreView.ScoreText.text);
            Assert.AreEqual("500", scoreView.BestScoreText.text);

            var changed = new WorldScoreChangedContext(150, 50);
            _visualManager.PlayScoreChanged(changed);
            DG.Tweening.DOTween.Complete(scoreView.ScoreText.transform, true);
            Assert.AreEqual("150", scoreView.ScoreText.text);
            // Best score remains unchanged during run
            Assert.AreEqual("500", scoreView.BestScoreText.text);
        }

        [Test]
        public void GameplayReactions_DelegateToCachedReactors()
        {
            _visualManager.ConfigureForTest(reactors: new[] { _reactor });

            var lineClear = new WorldLineClearContext(2);
            _visualManager.PlayLineClear(lineClear);
            Assert.AreEqual(1, _reactor.LineClearCallCount);

            var tableClear = new WorldTableClearContext(10, 2);
            _visualManager.PlayTableClear(tableClear);
            Assert.AreEqual(1, _reactor.TableClearCallCount);

            var combo = new WorldComboContext(3);
            _visualManager.PlayComboChanged(combo);
            Assert.AreEqual(1, _reactor.ComboCallCount);

            var stress = new WorldStressContext(true, 0.8f);
            _visualManager.PlayStressStateChanged(stress);
            Assert.AreEqual(1, _reactor.StressCallCount);

            var themeChanged = new WorldThemeChangedContext("wood_crate", "pet_animals", 1, 0.65f);
            _visualManager.PlayThemeChanged(themeChanged);
            Assert.AreEqual(1, _reactor.ThemeChangedCallCount);

            _visualManager.PlayGameOver();
            Assert.AreEqual(1, _reactor.GameOverCallCount);

            _visualManager.ResetPresentation();
            Assert.AreEqual(1, _reactor.ResetCallCount);
        }

        private WorldScoreView CreateScoreView(GameObject parent)
        {
            var viewGo = new GameObject("ScorePanel") { hideFlags = HideFlags.HideAndDontSave };
            viewGo.transform.SetParent(parent.transform);
            var view = viewGo.AddComponent<WorldScoreView>();

            var textGo = new GameObject("ScoreText") { hideFlags = HideFlags.HideAndDontSave };
            textGo.transform.SetParent(viewGo.transform);
            var tmp = textGo.AddComponent<TMPro.TextMeshPro>();
            view.ScoreText = tmp;

            var bestTextGo = new GameObject("BestScoreText") { hideFlags = HideFlags.HideAndDontSave };
            bestTextGo.transform.SetParent(viewGo.transform);
            var bestTmp = bestTextGo.AddComponent<TMPro.TextMeshPro>();
            view.BestScoreText = bestTmp;
            return view;
        }

        private sealed class FakeReactor : IWorldGameplayReactor
        {
            public int LineClearCallCount { get; private set; }
            public int TableClearCallCount { get; private set; }
            public int ComboCallCount { get; private set; }
            public int StressCallCount { get; private set; }
            public int ThemeChangedCallCount { get; private set; }
            public int GameOverCallCount { get; private set; }
            public int ResetCallCount { get; private set; }

            public void PlayLineClear(in WorldLineClearContext context) => LineClearCallCount++;
            public void PlayTableClear(in WorldTableClearContext context) => TableClearCallCount++;
            public void PlayComboChanged(in WorldComboContext context) => ComboCallCount++;
            public void PlayStressStateChanged(in WorldStressContext context) => StressCallCount++;
            public void PlayThemeChanged(in WorldThemeChangedContext context) => ThemeChangedCallCount++;
            public void PlayGameOver() => GameOverCallCount++;
            public void ResetPresentation() => ResetCallCount++;
        }
    }
}
