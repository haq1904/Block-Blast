using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlockBlast.Features.WorldCustomization
{
    public sealed partial class WorldManager
    {
        public Task EnsureSelectedContentReadyAsync(
            WorldContentPresentation presentation,
            CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }

            _desiredPresentation = presentation;

            if (TryGetLiveActiveContent(out var liveContent) && string.Equals(liveContent.WorldId, _selectedWorldId, StringComparison.OrdinalIgnoreCase))
            {
                if (liveContent.CurrentPresentation != presentation)
                {
                    if (!liveContent.TrySetPresentation(presentation, out var error))
                    {
                        throw new InvalidOperationException($"Failed to apply presentation '{presentation}' to active content root: {error}");
                    }
                }

                if (presentation == WorldContentPresentation.WorldAndPlay)
                {
                    SynchronizeActiveWorldVisuals();
                }

                if (IsSelectedContentReady)
                {
                    return Task.CompletedTask;
                }
            }

            if (IsSelectedContentReady)
            {
                return Task.CompletedTask;
            }

            if (_contentRequestTask != null && !_contentRequestTask.IsCompleted)
            {
                return _contentRequestTask;
            }

            _contentRequestCts?.Cancel();
            _contentRequestCts?.Dispose();
            _contentRequestCts = CancellationTokenSource.CreateLinkedTokenSource(_destroyCts.Token, cancellationToken);
            var token = _contentRequestCts.Token;

            var task = ExecuteEnsureSelectedContentReadyAsync(presentation, token);
            _contentRequestTask = task;
            return task;
        }

        private async Task ExecuteEnsureSelectedContentReadyAsync(
            WorldContentPresentation targetPresentation,
            CancellationToken token)
        {
            await Task.Yield();

            try
            {
                token.ThrowIfCancellationRequested();

                if (this == null) return;
                if (_isChangingWorld) return;

                if (!TryGetSelectedWorld(out var definition))
                {
                    if (_catalog != null && !string.IsNullOrEmpty(_catalog.DefaultWorldId))
                    {
                        _catalog.TryGetWorld(_catalog.DefaultWorldId, out definition);
                        if (definition != null)
                        {
                            _selectedWorldId = definition.Id;
                            _selectionStore?.SaveSelectedWorldId(_selectedWorldId);
                        }
                    }

                    if (definition == null)
                    {
                        throw new InvalidOperationException($"Cannot ensure world readiness: no valid world definition found for ID '{_selectedWorldId}'.");
                    }
                }

                // Check if already loaded
                var scene = SceneManager.GetSceneByPath(definition.ContentScenePath);
                if (!scene.IsValid())
                {
                    string sceneName = System.IO.Path.GetFileNameWithoutExtension(definition.ContentScenePath);
                    scene = SceneManager.GetSceneByName(sceneName);
                }

                if (scene.IsValid() && scene.isLoaded)
                {
                    var roots = scene.GetRootGameObjects();
                    WorldContentSceneRoot foundRoot = null;
                    for (int i = 0; i < roots.Length; i++)
                    {
                        var root = roots[i].GetComponent<WorldContentSceneRoot>();
                        if (root != null)
                        {
                            foundRoot = root;
                            break;
                        }
                    }

                    if (foundRoot != null && string.Equals(foundRoot.WorldId, definition.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        _activeContentScene = scene;
                        _activeContentRoot = foundRoot;
                        if (!foundRoot.TrySetPresentation(targetPresentation, out var error))
                        {
                            throw new InvalidOperationException($"Failed to apply presentation '{targetPresentation}' to adopted content root: {error}");
                        }
                        if (targetPresentation == WorldContentPresentation.WorldAndPlay)
                        {
                            SynchronizeActiveWorldVisuals();
                        }
                        return;
                    }
                }

                _isChangingWorld = true;
                try
                {
                    await PerformContentSceneSwapAsync(definition, token);
                }
                finally
                {
                    _isChangingWorld = false;
                }

                if (!IsSelectedContentReady)
                {
                    throw new InvalidOperationException($"World content for '{definition.Id}' was loaded but failed readiness check for presentation '{targetPresentation}'.");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WorldManager] Failed to ensure selected world content readiness: {ex.Message}");
                throw;
            }
            finally
            {
                _contentRequestTask = null;
            }
        }

        private async Task PerformContentSceneSwapAsync(WorldDefinition targetDefinition, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            if (_sceneLoader == null)
            {
                throw new InvalidOperationException("Scene loader is null.");
            }

            Scene newScene = await _sceneLoader.LoadAdditiveAsync(targetDefinition.ContentScenePath, ct);
            ct.ThrowIfCancellationRequested();

            WorldContentSceneRoot candidateRoot = null;
            if (newScene.IsValid() && newScene.isLoaded)
            {
                var roots = newScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    var root = roots[i].GetComponent<WorldContentSceneRoot>();
                    if (root != null)
                    {
                        candidateRoot = root;
                        break;
                    }
                }
            }

            if (candidateRoot == null)
            {
                if (newScene.IsValid() && newScene.isLoaded)
                {
                    await _sceneLoader.UnloadAsync(newScene, CancellationToken.None);
                }
                throw new InvalidOperationException($"Content scene '{targetDefinition.ContentScenePath}' contains no WorldContentSceneRoot component on any root object.");
            }

            if (!string.Equals(candidateRoot.WorldId, targetDefinition.Id, StringComparison.OrdinalIgnoreCase))
            {
                if (newScene.IsValid() && newScene.isLoaded)
                {
                    await _sceneLoader.UnloadAsync(newScene, CancellationToken.None);
                }
                throw new InvalidOperationException($"Content scene root WorldId '{candidateRoot.WorldId}' does not match target definition ID '{targetDefinition.Id}'.");
            }

            Scene oldScene = _activeContentScene;
            IWorldContentScene oldRoot = _activeContentRoot;
            var targetPresentation = _desiredPresentation;

            // Deactivate old presentation first so old receiver unregisters cleanly
            if (oldRoot != null && oldRoot is UnityEngine.Object oldObj && oldObj != null)
            {
                oldRoot.TrySetPresentation(WorldContentPresentation.None, out _);
            }

            // Activate candidate with presentation according to active base scene
            if (!candidateRoot.TrySetPresentation(targetPresentation, out var presError))
            {
                candidateRoot.SetPresentation(WorldContentPresentation.None);
                if (newScene.IsValid() && newScene.isLoaded)
                {
                    await _sceneLoader.UnloadAsync(newScene, CancellationToken.None);
                }

                if (oldRoot != null && oldRoot is UnityEngine.Object oldRootObj && oldRootObj != null)
                {
                    oldRoot.TrySetPresentation(targetPresentation, out _);
                }

                throw new InvalidOperationException($"Failed to configure presentation for candidate world content root: {presError}");
            }

            _activeContentScene = newScene;
            _activeContentRoot = candidateRoot;

            if (targetPresentation == WorldContentPresentation.WorldAndPlay)
            {
                SynchronizeActiveWorldVisuals();
            }

            if (oldScene.IsValid() && oldScene.isLoaded && oldScene != newScene)
            {
                try
                {
                    await _sceneLoader.UnloadAsync(oldScene, ct);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[WorldManager] Failed to unload old content scene '{oldScene.name}': {ex.Message}");
                }
            }
        }

        private void HandleSceneUnloaded(Scene unloadedScene)
        {
            ClearActiveContentIfMatches(unloadedScene);
        }

        public void HandleSceneUnloadedForTest(Scene unloadedScene)
        {
            HandleSceneUnloaded(unloadedScene);
        }

        private void ClearActiveContentIfMatches(Scene unloadedScene)
        {
            if (unloadedScene.handle == default)
            {
                return;
            }

            if (_activeContentScene.handle != default && _activeContentScene == unloadedScene)
            {
                ClearActiveContent();
                if (_desiredPresentation != WorldContentPresentation.None && _destroyCts != null && !_destroyCts.IsCancellationRequested)
                {
                    _ = EnsureSelectedContentReadyAsync(_desiredPresentation, _destroyCts.Token);
                }
            }
        }

        private void ClearActiveContent()
        {
            _activeContentRoot = null;
            _activeContentScene = default;
        }
    }
}
