using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BlockBlast.Features.WorldCustomization.Domain;
using UnityEngine;

namespace BlockBlast.Features.WorldCustomization
{
    [CreateAssetMenu(fileName = "WorldCatalog", menuName = "BlockBlast/World Customization/World Catalog")]
    public sealed class WorldCatalogSO : ScriptableObject
    {
        private static readonly Regex StableIdRegex = new("^[a-z0-9][a-z0-9._-]{0,63}$", RegexOptions.Compiled);

        [SerializeField] private int _clientContentVersion = 1;
        [SerializeField] private string _defaultWorldId = "default";
        [SerializeField] private List<WorldDefinition> _worlds = new();

        public int ClientContentVersion => _clientContentVersion;
        public string DefaultWorldId => _defaultWorldId;
        public IReadOnlyList<WorldDefinition> Worlds => _worlds;

        public void InitializeForTest(string defaultWorldId, List<WorldDefinition> worlds, int clientContentVersion = 1)
        {
            _defaultWorldId = defaultWorldId;
            _worlds = worlds ?? new List<WorldDefinition>();
            _clientContentVersion = clientContentVersion;
        }

        public void SetData(int clientContentVersion, string defaultWorldId, IEnumerable<WorldDefinition> worlds)
        {
            _clientContentVersion = clientContentVersion;
            _defaultWorldId = defaultWorldId;
            _worlds.Clear();
            if (worlds != null)
            {
                _worlds.AddRange(worlds);
            }
        }

        public bool TryGetWorld(string worldId, out WorldDefinition definition)
        {
            definition = null;
            if (string.IsNullOrEmpty(worldId) || _worlds == null) return false;

            for (int i = 0; i < _worlds.Count; i++)
            {
                var candidate = _worlds[i];
                if (candidate != null && string.Equals(candidate.Id, worldId, StringComparison.OrdinalIgnoreCase))
                {
                    definition = candidate;
                    return true;
                }
            }
            return false;
        }

        public bool TryGetDefaultWorld(out WorldDefinition definition)
        {
            return TryGetWorld(_defaultWorldId, out definition);
        }

        public bool ValidateCatalog(out string error)
        {
            if (_clientContentVersion < 1)
            {
                error = $"ClientContentVersion must be >= 1, but was {_clientContentVersion}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(_defaultWorldId) || !StableIdRegex.IsMatch(_defaultWorldId))
            {
                error = $"DefaultWorldId '{_defaultWorldId}' is invalid. Must match regex '^[a-z0-9][a-z0-9._-]{{0,63}}$'.";
                return false;
            }

            if (_worlds == null || _worlds.Count == 0)
            {
                error = "World catalog contains no world definitions.";
                return false;
            }

            if (_worlds.Count > 64)
            {
                error = $"Catalog contains {_worlds.Count} worlds, exceeding maximum of 64.";
                return false;
            }

            var seenWorldIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenRequirementIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            WorldDefinition defaultDefinition = null;
            int totalRequirements = 0;

            for (int i = 0; i < _worlds.Count; i++)
            {
                var world = _worlds[i];
                if (world == null)
                {
                    error = $"World definition at index {i} is null.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(world.Id) || !StableIdRegex.IsMatch(world.Id))
                {
                    error = $"World definition at index {i} has invalid WorldId '{world.Id}'.";
                    return false;
                }

                if (!seenWorldIds.Add(world.Id))
                {
                    error = $"Duplicate WorldId '{world.Id}' at index {i}.";
                    return false;
                }

                if (string.Equals(world.Id, _defaultWorldId, StringComparison.OrdinalIgnoreCase))
                {
                    defaultDefinition = world;
                }

                if (string.IsNullOrWhiteSpace(world.DisplayName))
                {
                    error = $"World '{world.Id}' has empty DisplayName.";
                    return false;
                }

                if (world.PreviewImage == null)
                {
                    error = $"World '{world.Id}' is missing PreviewImage.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(world.ContentScenePath))
                {
                    error = $"World '{world.Id}' is missing required ContentScenePath.";
                    return false;
                }

                if (world.MinimumClientContentVersion < 1)
                {
                    error = $"World '{world.Id}' MinimumClientContentVersion must be >= 1, but was {world.MinimumClientContentVersion}.";
                    return false;
                }

                var reqs = world.Requirements;
                if (reqs != null)
                {
                    if (reqs.Count > 16)
                    {
                        error = $"World '{world.Id}' has {reqs.Count} requirements, exceeding maximum of 16.";
                        return false;
                    }

                    totalRequirements += reqs.Count;
                    if (totalRequirements > 256)
                    {
                        error = "Catalog total requirements exceed maximum of 256.";
                        return false;
                    }

                    for (int r = 0; r < reqs.Count; r++)
                    {
                        var req = reqs[r];
                        if (req == null)
                        {
                            error = $"World '{world.Id}' has null requirement at index {r}.";
                            return false;
                        }

                        if (string.IsNullOrWhiteSpace(req.RequirementId) || !StableIdRegex.IsMatch(req.RequirementId))
                        {
                            error = $"Requirement at index {r} in world '{world.Id}' has invalid RequirementId '{req.RequirementId}'.";
                            return false;
                        }

                        if (!seenRequirementIds.Add(req.RequirementId))
                        {
                            error = $"Duplicate RequirementId '{req.RequirementId}' in catalog.";
                            return false;
                        }

                        if (!WorldProgressSourceIds.IsValid(req.ProgressSourceId))
                        {
                            error = $"Requirement '{req.RequirementId}' has unsupported ProgressSourceId '{req.ProgressSourceId}'.";
                            return false;
                        }

                        if (req.TargetValue <= 0)
                        {
                            error = $"Requirement '{req.RequirementId}' has invalid TargetValue {req.TargetValue}. Must be > 0.";
                            return false;
                        }
                    }
                }
            }

            if (defaultDefinition == null)
            {
                error = $"Default world '{_defaultWorldId}' is not found in the catalog worlds list.";
                return false;
            }

            if (defaultDefinition.Requirements != null && defaultDefinition.Requirements.Count > 0)
            {
                error = $"Default world '{_defaultWorldId}' must have zero requirements.";
                return false;
            }

            if (defaultDefinition.MinimumClientContentVersion > _clientContentVersion)
            {
                error = $"Default world MinimumClientContentVersion ({defaultDefinition.MinimumClientContentVersion}) exceeds catalog ClientContentVersion ({_clientContentVersion}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
