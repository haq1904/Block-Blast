using System;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.State;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Intro
{
    /// <summary>
    /// Lightweight controller managing the intro scene duration and transition into LobbyScene.
    /// </summary>
    public sealed class IntroController : MonoBehaviour
    {
        [Header("View")]
        [SerializeField] private IntroLoadingView _loadingView;

        [Header("Timing Config")]
        [Tooltip("Visible duration in seconds before automatically loading LobbyScene.")]
        [SerializeField, Min(0.5f)] private float _displayDuration = 2.0f;

        [Tooltip("Whether tapping the screen skips the remaining intro delay immediately.")]
        [SerializeField] private bool _allowTapToSkip = true;

        private IGameFlowStateService _flowService;
        private bool _transitionRequested;
        private float _timer;

        private void Awake()
        {
            ServiceLocator.TryGet<IGameFlowStateService>(out _flowService);
        }

        private void Start()
        {
            if (_loadingView != null)
            {
                _loadingView.StartSpinning();
                if (_allowTapToSkip)
                {
                    _loadingView.ScreenTapped += OnScreenTapped;
                }
            }

            _timer = 0f;
            _transitionRequested = false;
        }

        private void Update()
        {
            if (_transitionRequested)
            {
                return;
            }

            _timer += Time.deltaTime;
            if (_timer >= _displayDuration)
            {
                _ = RequestLobbyTransitionAsync();
            }
        }

        private void OnScreenTapped()
        {
            if (!_transitionRequested)
            {
                _ = RequestLobbyTransitionAsync();
            }
        }

        public async Task RequestLobbyTransitionAsync()
        {
            if (_transitionRequested)
            {
                return;
            }

            if (_flowService == null && !ServiceLocator.TryGet<IGameFlowStateService>(out _flowService))
            {
                Debug.LogError("[IntroController] IGameFlowStateService not found in ServiceLocator.", this);
                return;
            }

            if (_flowService.IsTransitioning)
            {
                return;
            }

            _transitionRequested = true;

            if (_loadingView != null)
            {
                _loadingView.StopSpinning();
            }

            try
            {
                var result = await _flowService.RequestAsync(GameFlowIntent.CompleteIntro);
                if (!result.IsSuccess)
                {
                    _transitionRequested = false;
                    Debug.LogWarning($"[IntroController] CompleteIntro was not accepted: {result.RejectionReason}", this);
                }
            }
            catch (Exception exception)
            {
                _transitionRequested = false;
                Debug.LogException(exception, this);
            }
        }

        private void OnDisable()
        {
            if (_loadingView != null && _allowTapToSkip)
            {
                _loadingView.ScreenTapped -= OnScreenTapped;
            }
        }
    }
}
