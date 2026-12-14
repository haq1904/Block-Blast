using System;

namespace BlockBlast.Features.BlockSystem
{
    /// <summary>
    /// Service contract exposing persisted block drag sensitivity settings shared between Lobby Settings,
    /// Play Pause Panel, and BlockController input handling.
    /// </summary>
    public interface IDragSettingsService
    {
        float DragSensitivity { get; }
        float NormalizedSensitivity { get; }
        float MinSensitivity { get; }
        float MaxSensitivity { get; }
        float DefaultSensitivity { get; }
        bool IsDirty { get; }

        event Action<float> DragSensitivityChanged;

        void LoadAndApply();
        void SetDragSensitivity(float sensitivity);
        void SetNormalizedSensitivity(float normalized);
        void ResetToDefault();
        void Flush();
    }
}
