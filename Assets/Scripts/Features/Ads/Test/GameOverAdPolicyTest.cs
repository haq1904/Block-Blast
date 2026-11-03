using System.Collections.Generic;
using NUnit.Framework;

namespace BlockBlast.Features.Ads.Test
{
    [TestFixture]
    public sealed class GameOverAdPolicyTest
    {
        [Test]
        public void InitialThreshold_WithinRangeThreeToFive()
        {
            for (int i = 0; i < 50; i++)
            {
                var policy = new GameOverAdPolicy();
                Assert.GreaterOrEqual(policy.CurrentThreshold, GameOverAdPolicy.MinThreshold);
                Assert.LessOrEqual(policy.CurrentThreshold, GameOverAdPolicy.MaxThreshold);
            }
        }

        [Test]
        public void CustomThresholdSequence_CyclesDeterministicValues()
        {
            var sequence = new Queue<int>(new[] { 3, 4, 5, 2, 6 });
            var policy = new GameOverAdPolicy(() => sequence.Dequeue());

            Assert.AreEqual(3, policy.CurrentThreshold);

            // Attempt resets and rerolls
            policy.OnInterstitialAttempted();
            Assert.AreEqual(4, policy.CurrentThreshold);

            policy.OnInterstitialAttempted();
            Assert.AreEqual(5, policy.CurrentThreshold);

            // 2 is clamped to MinThreshold (3)
            policy.OnInterstitialAttempted();
            Assert.AreEqual(3, policy.CurrentThreshold);

            // 6 is clamped to MaxThreshold (5)
            policy.OnInterstitialAttempted();
            Assert.AreEqual(5, policy.CurrentThreshold);
        }

        [Test]
        public void RecordCompletedGame_IncrementsCount_AndBecomesEligibleOnlyAtThreshold()
        {
            var policy = new GameOverAdPolicy(() => 3);
            Assert.AreEqual(3, policy.CurrentThreshold);
            Assert.AreEqual(0, policy.CompletedGamesCount);
            Assert.IsFalse(policy.IsInterstitialEligible);

            policy.RecordCompletedGame();
            Assert.AreEqual(1, policy.CompletedGamesCount);
            Assert.IsFalse(policy.IsInterstitialEligible);

            policy.RecordCompletedGame();
            Assert.AreEqual(2, policy.CompletedGamesCount);
            Assert.IsFalse(policy.IsInterstitialEligible);

            policy.RecordCompletedGame();
            Assert.AreEqual(3, policy.CompletedGamesCount);
            Assert.IsTrue(policy.IsInterstitialEligible);
        }

        [Test]
        public void OnInterstitialAttempted_ResetsCount_AndRerollsThreshold()
        {
            var queue = new Queue<int>(new[] { 3, 5 });
            var policy = new GameOverAdPolicy(() => queue.Dequeue());

            policy.RecordCompletedGame();
            policy.RecordCompletedGame();
            policy.RecordCompletedGame();
            Assert.IsTrue(policy.IsInterstitialEligible);

            policy.OnInterstitialAttempted();
            Assert.AreEqual(0, policy.CompletedGamesCount);
            Assert.AreEqual(5, policy.CurrentThreshold);
            Assert.IsFalse(policy.IsInterstitialEligible);
        }

        [Test]
        public void ReviveOffer_AllowedOncePerRun_ResetClearsUsedState()
        {
            var policy = new GameOverAdPolicy();
            Assert.IsTrue(policy.CanOfferRevive);
            Assert.IsFalse(policy.ReviveUsedInCurrentRun);

            policy.MarkReviveUsed();
            Assert.IsFalse(policy.CanOfferRevive);
            Assert.IsTrue(policy.ReviveUsedInCurrentRun);

            policy.ResetRunState();
            Assert.IsTrue(policy.CanOfferRevive);
            Assert.IsFalse(policy.ReviveUsedInCurrentRun);
        }
    }
}
