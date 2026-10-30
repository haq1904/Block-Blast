using System;
using System.IO;

namespace BlockBlast.Features.WorldCustomization.Cloud.Persistence
{
    public sealed class FileWorldCustomizationSnapshotCache : IWorldCustomizationSnapshotCache
    {
        private readonly string _rootDirectory;
        private readonly WorldCustomizationCacheSerializer _serializer;

        public FileWorldCustomizationSnapshotCache(
            string rootDirectory,
            WorldCustomizationCacheSerializer serializer = null)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                throw new ArgumentException("Root directory cannot be null or empty.", nameof(rootDirectory));
            }

            _rootDirectory = rootDirectory;
            _serializer = serializer ?? new WorldCustomizationCacheSerializer();
        }

        public string GetScopedFilePath(WorldCustomizationCacheScope scope)
        {
            string scopeDir = Path.Combine(_rootDirectory, scope.GetRelativeDirectoryPath());
            return Path.Combine(scopeDir, WorldCustomizationCloudConstants.SnapshotCacheFileName);
        }

        public bool TryLoad(WorldCustomizationCacheScope scope, out WorldCustomizationSnapshot snapshot)
        {
            snapshot = null;

            try
            {
                string filePath = GetScopedFilePath(scope);
                string bakPath = filePath + ".bak";

                if (File.Exists(filePath))
                {
                    try
                    {
                        string json = File.ReadAllText(filePath);
                        if (_serializer.TryDeserializeEnvelope(json, scope, out var loaded, out _))
                        {
                            snapshot = loaded;
                            return true;
                        }
                    }
                    catch
                    {
                        // File corrupted or bad schema, fall back to backup.
                    }
                }

                if (File.Exists(bakPath))
                {
                    try
                    {
                        string bakJson = File.ReadAllText(bakPath);
                        if (_serializer.TryDeserializeEnvelope(bakJson, scope, out var loadedBak, out _))
                        {
                            snapshot = loadedBak;
                            try
                            {
                                File.Copy(bakPath, filePath, true);
                            }
                            catch
                            {
                                // Recovery copy failed, but in-memory snapshot is valid.
                            }

                            return true;
                        }
                    }
                    catch
                    {
                        // Backup file also corrupted.
                    }
                }
            }
            catch
            {
                // Suppress storage I/O failures
            }

            return false;
        }

        public bool Save(WorldCustomizationCacheScope scope, WorldCustomizationSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return false;
            }

            string filePath = GetScopedFilePath(scope);
            string tmpPath = filePath + ".tmp";
            string bakPath = filePath + ".bak";

            try
            {
                // Dominance rule check
                if (TryLoad(scope, out var currentSnapshot) && currentSnapshot != null)
                {
                    bool worldRegressed = snapshot.WorldStateRevision < currentSnapshot.WorldStateRevision;
                    bool gcRegressed = snapshot.EvaluatedGameCenterRevision < currentSnapshot.EvaluatedGameCenterRevision;

                    if (worldRegressed || gcRegressed)
                    {
                        return false;
                    }

                    if (snapshot.WorldStateRevision == currentSnapshot.WorldStateRevision &&
                        snapshot.EvaluatedGameCenterRevision == currentSnapshot.EvaluatedGameCenterRevision &&
                        snapshot.ServerCatalogVersion == currentSnapshot.ServerCatalogVersion &&
                        string.Equals(snapshot.SelectedWorldId, currentSnapshot.SelectedWorldId, StringComparison.Ordinal) &&
                        File.Exists(filePath))
                    {
                        return true;
                    }
                }

                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string json = _serializer.SerializeEnvelope(scope, snapshot, nowUnix);
                File.WriteAllText(tmpPath, json);

                if (File.Exists(filePath))
                {
                    File.Copy(filePath, bakPath, true);
                    File.Delete(filePath);
                }

                File.Move(tmpPath, filePath);

                if (File.Exists(tmpPath))
                {
                    try { File.Delete(tmpPath); } catch { }
                }

                return true;
            }
            catch
            {
                if (File.Exists(tmpPath))
                {
                    try { File.Delete(tmpPath); } catch { }
                }

                return false;
            }
        }

        public void Clear(WorldCustomizationCacheScope scope)
        {
            try
            {
                string filePath = GetScopedFilePath(scope);
                string tmpPath = filePath + ".tmp";
                string bakPath = filePath + ".bak";

                if (File.Exists(filePath)) File.Delete(filePath);
                if (File.Exists(tmpPath)) File.Delete(tmpPath);
                if (File.Exists(bakPath)) File.Delete(bakPath);
            }
            catch
            {
                // Suppress storage I/O errors
            }
        }
    }
}
