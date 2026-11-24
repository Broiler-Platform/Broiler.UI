namespace Broiler.UI;

/// <summary>
/// Optional host capability for toggling native fullscreen presentation and inhibiting display sleep
/// during active media playback.
/// </summary>
public interface IUiDisplayStateHost
{
    bool IsFullscreen { get; }

    bool KeepScreenAwake { get; }

    bool TrySetFullscreen(bool fullscreen);

    bool TrySetKeepScreenAwake(bool keepAwake);
}
