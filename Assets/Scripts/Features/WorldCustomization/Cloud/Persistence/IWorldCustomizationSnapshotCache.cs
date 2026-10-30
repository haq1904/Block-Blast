using BlockBlast.Features.WorldCustomization.Cloud;

namespace BlockBlast.Features.WorldCustomization.Cloud.Persistence
{
    public interface IWorldCustomizationSnapshotCache
    {
        string GetScopedFilePath(WorldCustomizationCacheScope scope);
        bool TryLoad(WorldCustomizationCacheScope scope, out WorldCustomizationSnapshot snapshot);
        bool Save(WorldCustomizationCacheScope scope, WorldCustomizationSnapshot snapshot);
        void Clear(WorldCustomizationCacheScope scope);
    }
}
