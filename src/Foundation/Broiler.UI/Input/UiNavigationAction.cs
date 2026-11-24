namespace Broiler.UI;

/// <summary>
/// Cardinal directions used for 2D spatial focus traversal.
/// </summary>
public enum UiNavigationDirection
{
    Up = 0,
    Down = 1,
    Left = 2,
    Right = 3,
}

/// <summary>
/// Platform-neutral navigation and media transport intents mapped from keyboard, remote, D-pad, or controller input.
/// </summary>
public enum UiNavigationAction
{
    None = 0,
    Up,
    Down,
    Left,
    Right,
    Select,
    Back,
    ContextMenu,
    PageUp,
    PageDown,
    PlayPause,
    Stop,
    SeekForward,
    SeekBackward,
    NextTrack,
    PreviousTrack,
    VolumeUp,
    VolumeDown,
    Mute,
}
