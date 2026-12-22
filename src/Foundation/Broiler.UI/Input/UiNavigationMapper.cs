using System;
using Broiler.Input.Keyboard;

namespace Broiler.UI;

/// <summary>
/// Translates neutral <see cref="UiInputEvent"/> key events from keyboards, IR/HDMI-CEC remotes,
/// TV D-pads, and controller button mappings into <see cref="UiNavigationAction"/> intents.
/// </summary>
public static class UiNavigationMapper
{
    // Standard virtual-key codes shared across Win32 / web / neutral HID bridges.
    private const int VkBack = 0x08;
    private const int VkReturn = 0x0D;
    private const int VkEscape = 0x1B;
    private const int VkSpace = 0x20;
    private const int VkPageUp = 0x21;
    private const int VkPageDown = 0x22;
    private const int VkLeft = 0x25;
    private const int VkUp = 0x26;
    private const int VkRight = 0x27;
    private const int VkDown = 0x28;
    private const int VkApps = 0x5D;
    private const int VkBrowserBack = 0xA6;
    private const int VkVolumeMute = 0xAD;
    private const int VkVolumeDown = 0xAE;
    private const int VkVolumeUp = 0xAF;
    private const int VkMediaNextTrack = 0xB0;
    private const int VkMediaPrevTrack = 0xB1;
    private const int VkMediaStop = 0xB2;
    private const int VkMediaPlayPause = 0xB3;

    public static bool TryGetDirection(UiNavigationAction action, out UiNavigationDirection direction)
    {
        switch (action)
        {
            case UiNavigationAction.Up:
                direction = UiNavigationDirection.Up;
                return true;
            case UiNavigationAction.Down:
                direction = UiNavigationDirection.Down;
                return true;
            case UiNavigationAction.Left:
                direction = UiNavigationDirection.Left;
                return true;
            case UiNavigationAction.Right:
                direction = UiNavigationDirection.Right;
                return true;
            default:
                direction = default;
                return false;
        }
    }

    public static bool TryMap(UiInputEvent input, out UiNavigationAction action)
    {
        ArgumentNullException.ThrowIfNull(input);
        action = UiNavigationAction.None;

        if (input.Kind != UiInputEventKind.KeyboardKey || input.KeyTransition != KeyboardKeyTransition.Down)
            return false;

        // Hardware media keys work regardless of Shift state, while navigation keys require no Ctrl/Alt/Win chord.
        const KeyboardModifierState NonShiftChords =
            KeyboardModifierState.Control | KeyboardModifierState.LeftControl | KeyboardModifierState.RightControl |
            KeyboardModifierState.Alt | KeyboardModifierState.LeftAlt | KeyboardModifierState.RightAlt |
            KeyboardModifierState.LeftWindows | KeyboardModifierState.RightWindows;
        if ((input.KeyModifiers & NonShiftChords) != KeyboardModifierState.None)
            return false;

        action = MapByKeyName(input.KeyName);
        if (action == UiNavigationAction.None && input.VirtualKey is { } virtualKey)
            action = MapByVirtualKey(virtualKey);

        return action != UiNavigationAction.None;
    }

    private static UiNavigationAction MapByKeyName(string? keyName)
    {
        if (string.IsNullOrEmpty(keyName))
            return UiNavigationAction.None;

        return keyName switch
        {
            "Up" or "ArrowUp" or "DPAD_UP" or "GamepadDPadUp" or "GamepadLeftThumbstickUp" => UiNavigationAction.Up,
            "Down" or "ArrowDown" or "DPAD_DOWN" or "GamepadDPadDown" or "GamepadLeftThumbstickDown" => UiNavigationAction.Down,
            "Left" or "ArrowLeft" or "DPAD_LEFT" or "GamepadDPadLeft" or "GamepadLeftThumbstickLeft" => UiNavigationAction.Left,
            "Right" or "ArrowRight" or "DPAD_RIGHT" or "GamepadDPadRight" or "GamepadLeftThumbstickRight" => UiNavigationAction.Right,
            "Enter" or "NumpadEnter" or "Return" or "Space" or "Spacebar" or "Select" or "DPAD_CENTER" or "BUTTON_A" or "GamepadA" => UiNavigationAction.Select,
            "Escape" or "Back" or "BrowserBack" or "GoBack" or "Backspace" or "BUTTON_B" or "GamepadB" => UiNavigationAction.Back,
            "ContextMenu" or "Apps" or "Menu" or "Info" or "Guide" or "BUTTON_Y" or "GamepadY" or "GamepadMenu" => UiNavigationAction.ContextMenu,
            "PageUp" or "ChannelUp" or "CHANNEL_UP" or "GamepadLeftShoulder" => UiNavigationAction.PageUp,
            "PageDown" or "ChannelDown" or "CHANNEL_DOWN" or "GamepadRightShoulder" => UiNavigationAction.PageDown,
            "MediaPlayPause" or "MediaPlay" or "MediaPause" or "MEDIA_PLAY_PAUSE" or "MEDIA_PLAY" or "MEDIA_PAUSE" => UiNavigationAction.PlayPause,
            "MediaStop" or "MEDIA_STOP" => UiNavigationAction.Stop,
            "MediaFastForward" or "MEDIA_FAST_FORWARD" or "GamepadRightTrigger" => UiNavigationAction.SeekForward,
            "MediaRewind" or "MEDIA_REWIND" or "GamepadLeftTrigger" => UiNavigationAction.SeekBackward,
            "MediaTrackNext" or "MEDIA_NEXT" => UiNavigationAction.NextTrack,
            "MediaTrackPrevious" or "MEDIA_PREVIOUS" => UiNavigationAction.PreviousTrack,
            "AudioVolumeUp" or "VolumeUp" or "VOLUME_UP" => UiNavigationAction.VolumeUp,
            "AudioVolumeDown" or "VolumeDown" or "VOLUME_DOWN" => UiNavigationAction.VolumeDown,
            "AudioVolumeMute" or "VolumeMute" or "VOLUME_MUTE" => UiNavigationAction.Mute,
            _ => UiNavigationAction.None,
        };
    }

    private static UiNavigationAction MapByVirtualKey(int code) => code switch
    {
        VkUp => UiNavigationAction.Up,
        VkDown => UiNavigationAction.Down,
        VkLeft => UiNavigationAction.Left,
        VkRight => UiNavigationAction.Right,
        VkReturn or VkSpace => UiNavigationAction.Select,
        VkEscape or VkBrowserBack or VkBack => UiNavigationAction.Back,
        VkApps => UiNavigationAction.ContextMenu,
        VkPageUp => UiNavigationAction.PageUp,
        VkPageDown => UiNavigationAction.PageDown,
        VkMediaPlayPause => UiNavigationAction.PlayPause,
        VkMediaStop => UiNavigationAction.Stop,
        VkMediaNextTrack => UiNavigationAction.NextTrack,
        VkMediaPrevTrack => UiNavigationAction.PreviousTrack,
        VkVolumeUp => UiNavigationAction.VolumeUp,
        VkVolumeDown => UiNavigationAction.VolumeDown,
        VkVolumeMute => UiNavigationAction.Mute,
        _ => UiNavigationAction.None,
    };
}
