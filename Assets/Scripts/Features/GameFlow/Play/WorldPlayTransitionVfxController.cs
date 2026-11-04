using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Play
{
    /// <summary>
    /// World-owned controller managing play table fog transitions,
    /// registering the IWorldPlayTransitionVfxService for the selected world.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldPlayTransitionVfxController : MonoBehaviour, IWorldPlayTransitionVfxService
    {
        [Tooltip("The passive fog transition view.")]
        [SerializeField] private PlayTableFogTransitionView _view;

        private bool _isServiceRegistered;
        private bool _coverRequested;
        private bool _coverCompleted;
        private Task _activeCoverTask;
        private Task _activeRevealTask;

        public PlayTableFogTransitionView View
        {
            get => _view;
            set => _view = value;
        }

        public bool IsServiceRegistered => _isServiceRegistered;
        public bool IsReady => this != null && isActiveAndEnabled && _view != null;
        public bool IsCovered => _coverCompleted && _view != null && _view.IsCovered;
        public bool IsCoverRequested => _coverRequested;
        public bool IsCoverCompleted => _coverCompleted;

        private void Awake()
        {
            if (_view == null)
            {
                _view = GetComponent<PlayTableFogTransitionView>();
            }
        }

        private void OnEnable()
        {
            TryRegisterTransitionService();
        }

        private void OnDisable()
        {
            ReleaseLifecycleOwnership();
            ResetImmediate();
        }

        private void OnDestroy()
        {
            ReleaseLifecycleOwnership();
            ResetImmediate();
        }

        private void TryRegisterTransitionService()
        {
            if (_isServiceRegistered)
            {
                return;
            }

            if (ServiceLocator.TryGet<IWorldPlayTransitionVfxService>(out var current) && current != null)
            {
                if (ReferenceEquals(current, this))
                {
                    _isServiceRegistered = true;
                    return;
                }

                Debug.LogWarning("[WorldPlayTransitionVfxController] An active IWorldPlayTransitionVfxService is already registered. Disabling duplicate controller.", this);
                enabled = false;
                return;
            }

            ServiceLocator.Register<IWorldPlayTransitionVfxService>(this);
            _isServiceRegistered = true;
        }

        private void ReleaseLifecycleOwnership()
        {
            if (_isServiceRegistered)
            {
                ServiceLocator.Unregister<IWorldPlayTransitionVfxService>(this);
                _isServiceRegistered = false;
            }
        }

        /// <summary>
        /// Requests the fog curtains to cover the play table.
        /// Idempotent: repeated calls during an ongoing cover return the same task.
        /// </summary>
        public Task CoverTableAsync(CancellationToken cancellationToken = default)
        {
            if (_activeCoverTask != null && !_activeCoverTask.IsCompleted)
            {
                return _activeCoverTask;
            }

            _coverRequested = true;
            _coverCompleted = false;

            if (_view == null)
            {
                _coverCompleted = true;
                return Task.CompletedTask;
            }

            _activeCoverTask = ExecuteCoverAsync(cancellationToken);
            return _activeCoverTask;
        }

        private async Task ExecuteCoverAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _view.PlayCoverAsync(cancellationToken);
                _coverCompleted = true;
            }
            catch (OperationCanceledException)
            {
                ResetImmediate();
                throw;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorldPlayTransitionVfxController] Cover failed: {ex.Message}", this);
                ResetImmediate();
                throw;
            }
            finally
            {
                _activeCoverTask = null;
            }
        }

        /// <summary>
        /// Requests the fog curtains to reveal the play table.
        /// Idempotent: repeated calls during an ongoing reveal return the same task.
        /// </summary>
        public Task RevealTableAsync(CancellationToken cancellationToken = default)
        {
            if (_activeRevealTask != null && !_activeRevealTask.IsCompleted)
            {
                return _activeRevealTask;
            }

            _coverRequested = false;
            _coverCompleted = false;
            _activeCoverTask = null;

            if (_view == null)
            {
                return Task.CompletedTask;
            }

            _activeRevealTask = ExecuteRevealAsync(cancellationToken);
            return _activeRevealTask;
        }

        private async Task ExecuteRevealAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _view.PlayRevealAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                ResetImmediate();
                throw;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorldPlayTransitionVfxController] Reveal failed: {ex.Message}", this);
                ResetImmediate();
                throw;
            }
            finally
            {
                _activeRevealTask = null;
            }
        }

        /// <summary>
        /// Immediately resets state and restores the fog view to hidden starting state.
        /// </summary>
        public void ResetImmediate()
        {
            _coverRequested = false;
            _coverCompleted = false;
            _activeCoverTask = null;
            _activeRevealTask = null;

            if (_view != null)
            {
                _view.ResetImmediate();
            }
        }
    }
}
