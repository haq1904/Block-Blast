using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlockBlast.Features.WorldCustomization
{
    public sealed class UnityWorldContentSceneLoader : IWorldContentSceneLoader
    {
        public async Task<Scene> LoadAdditiveAsync(string scenePath, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(scenePath))
            {
                throw new ArgumentException("Scene path must not be null or empty.", nameof(scenePath));
            }

            var op = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
            if (op == null)
            {
                throw new InvalidOperationException($"Failed to load scene at '{scenePath}'. Verify it is in Build Settings.");
            }

            while (!op.isDone)
            {
                await Task.Yield();
            }

            var scene = SceneManager.GetSceneByPath(scenePath);
            if (!scene.IsValid())
            {
                string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                scene = SceneManager.GetSceneByName(sceneName);
            }

            if (!scene.IsValid() || !scene.isLoaded)
            {
                throw new InvalidOperationException($"Scene loaded from '{scenePath}' is invalid or not loaded.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            return scene;
        }

        public async Task UnloadAsync(Scene scene, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return;
            }

            var op = SceneManager.UnloadSceneAsync(scene);
            if (op == null)
            {
                return;
            }

            while (!op.isDone)
            {
                await Task.Yield();
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
