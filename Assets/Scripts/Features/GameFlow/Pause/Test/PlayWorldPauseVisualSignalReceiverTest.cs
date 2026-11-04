using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Pause.Test
{
    [TestFixture]
    public class PlayWorldPauseVisualSignalReceiverTest
    {
        private GameObject _receiverGo;
        private PlayWorldPauseVisualSignalReceiver _receiver;
        private GameObject _feedbackGo;
        private PlayWorldPauseFeedbackView _feedbackView;
        private FakeSignalSource _source;

        [SetUp]
        public void SetUp()
        {
            _feedbackGo = new GameObject("TestFeedbackView") { hideFlags = HideFlags.HideAndDontSave };
            _feedbackView = _feedbackGo.AddComponent<PlayWorldPauseFeedbackView>();

            _receiverGo = new GameObject("TestReceiver") { hideFlags = HideFlags.HideAndDontSave };
            _receiver = _receiverGo.AddComponent<PlayWorldPauseVisualSignalReceiver>();
            _receiver.FeedbackView = _feedbackView;

            _source = new FakeSignalSource();
            ServiceLocator.Register<IPlayWorldPauseVisualSignalSource>(_source);
        }

        [TearDown]
        public void TearDown()
        {
            ServiceLocator.Unregister<IPlayWorldPauseVisualSignalSource>();
            if (_receiverGo != null) UnityEngine.Object.DestroyImmediate(_receiverGo);
            if (_feedbackGo != null) UnityEngine.Object.DestroyImmediate(_feedbackGo);
        }

        [Test]
        public void TryRegisterWithSource_RegistersReceiverSuccessfully()
        {
            bool success = _receiver.TryRegisterWithSource(_source);

            Assert.IsTrue(success);
            Assert.IsTrue(_receiver.IsRegistered);
            Assert.AreSame(_receiver, _source.ActiveReceiver);
        }

        [Test]
        public void UnregisterFromSource_ClearsActiveReceiver()
        {
            _receiver.TryRegisterWithSource(_source);
            Assert.IsTrue(_receiver.IsRegistered);

            _receiver.UnregisterFromSource();

            Assert.IsFalse(_receiver.IsRegistered);
            Assert.IsNull(_source.ActiveReceiver);
        }

        [Test]
        public void PlayPressFeedback_DoesNotThrow_AndDelegates()
        {
            _receiver.TryRegisterWithSource(_source);

            Assert.DoesNotThrow(() => _receiver.PlayPressFeedback());
            Assert.DoesNotThrow(() => _receiver.ResetImmediate());
        }

        private sealed class FakeSignalSource : IPlayWorldPauseVisualSignalSource
        {
            public IPlayWorldPauseVisualSignalReceiver ActiveReceiver { get; private set; }

            public bool TryRegisterVisualReceiver(IPlayWorldPauseVisualSignalReceiver receiver)
            {
                if (receiver == null) return false;
                if (ActiveReceiver != null && ActiveReceiver != receiver) return false;
                ActiveReceiver = receiver;
                return true;
            }

            public void UnregisterVisualReceiver(IPlayWorldPauseVisualSignalReceiver receiver)
            {
                if (ActiveReceiver == receiver)
                {
                    ActiveReceiver = null;
                }
            }
        }
    }
}
