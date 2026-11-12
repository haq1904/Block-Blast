using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Audio;
using BlockBlast.Features.GameFlow.Camera;
using BlockBlast.Features.GameFlow.Play;
using BlockBlast.Features.GameFlow.State;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    public sealed partial class LobbyController : MonoBehaviour, ILobbyPlayTransitionParticipant
    {
        private bool _cameraMovedToPlay;
        public async Task RequestPlayAsync(bool isWorldPlay = false)
        {
            if (_playRequested)
            {
                return;
            }

            if (_flowService == null && !ServiceLocator.TryGet<IGameFlowStateService>(out _flowService))
            {
                Debug.LogError("[LobbyController] IGameFlowStateService not found in ServiceLocator.", this);
                return;
            }

            if (_flowService.IsTransitioning)
            {
                return;
            }

            _playRequested = true;
            CancellationToken localToken = _destroyCts != null ? _destroyCts.Token : default;

            try
            {
                var result = await _flowService.RequestAsync(GameFlowIntent.StartPlay);
                if (this == null || !isActiveAndEnabled || localToken.IsCancellationRequested)
                {
                    return;
                }

                if (!result.IsSuccess)
                {
                    ResetInputState();
                    Debug.LogWarning($"[LobbyController] StartPlay intent rejected: {result.RejectionReason}", this);
                }
            }
            catch (OperationCanceledException)
            {
                // Benign lifecycle cancellation on shutdown
            }
            catch (Exception ex)
            {
                if (this != null && isActiveAndEnabled && !localToken.IsCancellationRequested)
                {
                    ResetInputState();
                    Debug.LogException(ex, this);
                }
            }
        }

        public async Task PrepareForPlayAsync(CancellationToken serviceLifetime)
        {
            _playRequested = true;

            if (_uiRouter != null)
            {
                _uiRouter.HideAll();
            }

            SetWorldButtonsInteractable(false);

            if (!ServiceLocator.TryGet<IWorldCameraTransitionService>(out var cameraService) || cameraService == null)
            {
                Debug.LogError("[LobbyController] IWorldCameraTransitionService not found in ServiceLocator.", this);
                throw new InvalidOperationException("[LobbyController] IWorldCameraTransitionService not found in ServiceLocator.");
            }

            if (!ServiceLocator.TryGet<IWorldPlayTransitionVfxService>(out var transitionVfx) || transitionVfx == null || !transitionVfx.IsReady)
            {
                Debug.LogError("[LobbyController] Required IWorldPlayTransitionVfxService not found or not ready in ServiceLocator.", this);
                throw new InvalidOperationException("[LobbyController] Required IWorldPlayTransitionVfxService not found or not ready in ServiceLocator.");
            }

            using var linkedCts = _destroyCts != null
                ? CancellationTokenSource.CreateLinkedTokenSource(serviceLifetime, _destroyCts.Token)
                : null;
            CancellationToken token = linkedCts != null ? linkedCts.Token : serviceLifetime;

            ServiceLocator.TryGet<IGameMusicService>(out var musicService);
            Task musicTask = musicService != null
                ? musicService.TransitionToPlayingAsync(token)
                : Task.CompletedTask;

            try
            {
                Task fogCoverTask = transitionVfx.CoverTableAsync(token);
                Task cameraTask = cameraService.MoveToPlayAsync(token);
                _cameraMovedToPlay = true;

                await fogCoverTask;

                Task buttonExitTask = PublishExitFeedbackAsync(token);

                await Task.WhenAll(cameraTask, buttonExitTask, musicTask);
            }
            catch (OperationCanceledException)
            {
                // Rethrow directly without restoring; shutdown handles cancellation silently.
                throw;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LobbyController] Play transition failed: {ex.Message}. Snapping camera back to Lobby.", this);
                throw;
            }
        }

        public async Task RestoreLobbyAfterFailureAsync(CancellationToken serviceLifetime)
        {
            if (this == null || !isActiveAndEnabled || serviceLifetime.IsCancellationRequested)
            {
                return;
            }

            if (ServiceLocator.TryGet<IGameMusicService>(out var musicService))
            {
                musicService.RestoreLobbyImmediate();
            }

            if (ServiceLocator.TryGet<IWorldPlayTransitionVfxService>(out var transitionVfx))
            {
                transitionVfx.ResetImmediate();
            }

            ResetVisualReceiverImmediate();

            if (ServiceLocator.TryGet<IWorldCameraTransitionService>(out var cameraService))
            {
                if (!_cameraMovedToPlay)
                {
                    cameraService.SnapToLobby();
                }
                else
                {
                    try
                    {
                        await cameraService.MoveToLobbyAsync(serviceLifetime);
                    }
                    catch
                    {
                        cameraService.SnapToLobby();
                    }
                }
            }

            if (this != null && isActiveAndEnabled && !serviceLifetime.IsCancellationRequested)
            {
                ResetInputState();
            }
        }

        private void ResetInputState()
        {
            _playRequested = false;
            _cameraMovedToPlay = false;
            SetWorldButtonsInteractable(true);
        }
    }
}
