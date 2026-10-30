using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BlockBlast.Features.WorldCustomization.Cloud.Persistence
{
    public readonly struct WorldCustomizationCacheScope : IEquatable<WorldCustomizationCacheScope>
    {
        public string EnvironmentName { get; }
        public string PlayerId { get; }
        public string HashedPlayerId { get; }

        public WorldCustomizationCacheScope(string environmentName, string playerId)
        {
            if (string.IsNullOrWhiteSpace(environmentName))
            {
                throw new ArgumentException("EnvironmentName cannot be null, empty, or whitespace.", nameof(environmentName));
            }

            if (string.IsNullOrWhiteSpace(playerId))
            {
                throw new ArgumentException("PlayerId cannot be null, empty, or whitespace.", nameof(playerId));
            }

            EnvironmentName = environmentName.Trim();
            PlayerId = playerId.Trim();
            HashedPlayerId = ComputeSha256Hex(PlayerId);
        }

        public string GetRelativeDirectoryPath()
        {
            string safeEnv = SanitizeSegment(EnvironmentName);
            return Path.Combine(safeEnv, HashedPlayerId);
        }

        private static string ComputeSha256Hex(string input)
        {
            using var sha = SHA256.Create();
            byte[] bytes = Encoding.UTF8.GetBytes(input);
            byte[] hash = sha.ComputeHash(bytes);
            var sb = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                sb.Append(hash[i].ToString("x2"));
            }

            return sb.ToString();
        }

        public static string SanitizeSegment(string segment)
        {
            if (string.IsNullOrEmpty(segment)) return "unknown";

            var sb = new StringBuilder(segment.Length);
            char[] invalidChars = Path.GetInvalidFileNameChars();

            for (int i = 0; i < segment.Length; i++)
            {
                char c = segment[i];
                if (c == '.' || c == '/' || c == '\\' || Array.IndexOf(invalidChars, c) >= 0)
                {
                    sb.Append('_');
                }
                else
                {
                    sb.Append(c);
                }
            }

            string result = sb.ToString().Trim();
            return string.IsNullOrEmpty(result) ? "unknown" : result;
        }

        public bool Equals(WorldCustomizationCacheScope other)
        {
            return string.Equals(EnvironmentName, other.EnvironmentName, StringComparison.Ordinal)
                && string.Equals(PlayerId, other.PlayerId, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is WorldCustomizationCacheScope other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + (EnvironmentName != null ? StringComparer.Ordinal.GetHashCode(EnvironmentName) : 0);
                hash = hash * 31 + (PlayerId != null ? StringComparer.Ordinal.GetHashCode(PlayerId) : 0);
                return hash;
            }
        }

        public static bool operator ==(WorldCustomizationCacheScope left, WorldCustomizationCacheScope right) => left.Equals(right);
        public static bool operator !=(WorldCustomizationCacheScope left, WorldCustomizationCacheScope right) => !left.Equals(right);

        public override string ToString() => $"[WorldCacheScope: Env={EnvironmentName}, HashedPlayerId={HashedPlayerId}]";
    }
}
