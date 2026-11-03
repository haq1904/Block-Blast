using System;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.GameFlow.Audio;
using BlockBlast.Features.GameFlow.Camera;
using BlockBlast.Features.GameFlow.Navigation;
using BlockBlast.Features.GameFlow.Play;
using UnityEngine;

namespace BlockBlast.Features.Lobby
{
    public sealed partial class LobbyController : MonoBehaviour
    {
        public async Task RequestPlayAsync(bool isWorldPlay = false)
        {
            if (_playRequested)
            {
                return;
            }

            if (_navigator != null && _navigator.IsTransitioning)
            {
                return;
            }

            _playRequested = true;

            if (_uiRouter != null)
            {
                _uiRouter.HideAll();
            }

            SetWorldButtonsInteractable(false);

            IWorldCameraTransitionService cameraService = null;
            if (!ServiceLocator.TryGet(out cameraService))
            {
                Debug.LogError("[LobbyController] IWorldCameraTransitionService not found in ServiceLocator.", this);
                ResetInputState();
                return;
            }

            IWorldPlayTransitionVfxService transitionVfx = null;
            if (!ServiceLocator.TryGet(out transitionVfx) || transitionVfx == null || !transitionVfx.IsReady)
            {
                Debug.LogError("[LobbyController] Required IWorldPlayTransitionVfxService not found or not ready in ServiceLocator.", this);
                ResetInputState();
                return;
            }

            CancellationToken token = _destroyCts != null ? _destroyCts.Token : CancellationToken.None;

            ServiceLocator.TryGet<IGameMusicService>(out var musicService);
            Task musicTask = musicService != null
                ? musicService.TransitionToPlayingAsync(token)
                : Task.CompletedTask;

            try
            {
                Task fogCoverTask = transitionVfx.CoverTableAsync(token);
                Task cameraTask = cameraService.MoveToPlayAsync(token);

                await fogCoverTask;

                Task buttonExitTask = PublishExitFeedbackAsync(token);

                await Task.WhenAll(cameraTask, buttonExitTask, musicTask);
            }
            catch (OperationCanceledException)
            {
                musicService?.RestoreLobbyImmediate();
                transitionVfx?.ResetImmediate();
                ResetVisualReceiverImmediate();
                cameraService.SnapToLobby();
                if (isActiveAndEnabled)
                {
                    ResetInputState();
                }
                return;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LobbyController] Play transition failed: {ex.Message}. Snapping camera back to Lobby.", this);
                musicService?.RestoreLobbyImmediate();
                transitionVfx?.ResetImmediate();
                ResetVisualReceiverImmediate();
                cameraService.SnapToLobby();
                if (isActiveAndEnabled)
                {
                    ResetInputState();
                }
                return;
            }

            try
            {
                if (_navigator == null)
                {
                    ServiceLocator.TryGet<IGameSceneNavigator>(out _navigator);
                }

                if (_navigator != null)
                {
                    await _navigator.LoadAsync(
                        GameSceneRoute.Play,
                        SceneTransitionPresentation.None,
                        0f,
                        CancellationToken.None);
                }
                else
                {
                    Debug.LogError("[LobbyController] IGameSceneNavigator not found in ServiceLocator.", this);
                    if (isActiveAndEnabled)
                    {
                        musicService?.RestoreLobbyImmediate();
                        transitionVfx?.ResetImmediate();
                        ResetVisualReceiverImmediate();
                        if (cameraService != null)
                        {
                            await cameraService.MoveToLobbyAsync(CancellationToken.None);
                        }
                        ResetInputState();
                    }
                }
            }
            catch (OperationCanceledException)
            {
                if (isActiveAndEnabled)
                {
                    musicService?.RestoreLobbyImmediate();
                    transitionVfx?.ResetImmediate();
                    ResetVisualReceiverImmediate();
                    if (cameraService != null)
                    {
                        cameraService.SnapToLobby();
                    }
                    ResetInputState();
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                if (isActiveAndEnabled)
                {
                    musicService?.RestoreLobbyImmediate();
                    transitionVfx?.ResetImmediate();
                    ResetVisualReceiverImmediate();
                    if (cameraService != null)
                    {
                        try
                        {
                            await cameraService.MoveToLobbyAsync(CancellationToken.None);
                        }
                        catch
                        {
                            cameraService.SnapToLobby();
                        }
                    }
                    ResetInputState();
                }
            }
        }

        private void ResetInputState()
        {
            _playRequested = false;
            SetWorldButtonsInteractable(true);
        }
    }
}
