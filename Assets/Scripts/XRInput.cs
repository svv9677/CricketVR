using UnityEngine;
using UnityEngine.XR;
using System.Collections.Generic;

/// Menu: the left controller's button with the three lines (the right one's is the headset's own).
public enum XRButton { A, B, X, Y, Menu, LeftTrigger, RightTrigger }

/// <summary>
/// Which presses the game itself may have. While a menu is open or the grip is being calibrated the
/// buttons belong to that: A in Settings must not bowl a ball, nor end a match behind the pause menu
/// (2026-12-23). The frame one closes counts too, so the press that locked a grip does nothing else.
/// </summary>
public static class GameButtons
{
    /// B closes a menu and Menu opens and closes it, so those two always get through.
    public static bool Blocked(XRButton button, bool overlayOpen, int frame, int lastOverlayFrame) =>
        button != XRButton.B && button != XRButton.Menu && (overlayOpen || frame <= lastOverlayFrame);
}

public static class XRInput
{
    private static readonly Dictionary<XRButton, bool> _prev = new Dictionary<XRButton, bool>();
    private static readonly List<InputDevice> _devices = new List<InputDevice>();

    public static bool Get(XRButton button)
    {
        GetMapping(button, out var chars, out var usage);
        _devices.Clear();
        InputDevices.GetDevicesWithCharacteristics(chars, _devices);
        for (int i = 0; i < _devices.Count; i++)
        {
            if (_devices[i].TryGetFeatureValue(usage, out bool val) && val)
                return true;
        }
        return false;
    }

    public static bool GetDown(XRButton button)
    {
        bool current = Get(button);
        _prev.TryGetValue(button, out bool prev);
        return current && !prev;
    }

    public static void LateUpdate()
    {
        _prev[XRButton.A] = Get(XRButton.A);
        _prev[XRButton.B] = Get(XRButton.B);
        _prev[XRButton.X] = Get(XRButton.X);
        _prev[XRButton.Y] = Get(XRButton.Y);
        _prev[XRButton.Menu] = Get(XRButton.Menu);
        _prev[XRButton.LeftTrigger] = Get(XRButton.LeftTrigger);
        _prev[XRButton.RightTrigger] = Get(XRButton.RightTrigger);
    }

    /// <summary>Thumbstick axes for one hand, with a small dead zone. Zero when absent.</summary>
    public static Vector2 GetThumbstick(bool leftHand, float deadZone = 0.15f)
    {
        var chars = (leftHand ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right)
                    | InputDeviceCharacteristics.Controller;
        _devices.Clear();
        InputDevices.GetDevicesWithCharacteristics(chars, _devices);
        for (int i = 0; i < _devices.Count; i++)
        {
            if (_devices[i].TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 val))
                return val.magnitude < deadZone ? Vector2.zero : val;
        }
        return Vector2.zero;
    }

    /// Where a controller, or the head, is in the tracking space.
    public static bool TryGetHand(bool leftHand, out Vector3 position) =>
        TryGetPosition((leftHand ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right) | InputDeviceCharacteristics.Controller, out position);

    public static bool TryGetHead(out Vector3 position) => TryGetPosition(InputDeviceCharacteristics.HeadMounted, out position);

    private static bool TryGetPosition(InputDeviceCharacteristics chars, out Vector3 position)
    {
        _devices.Clear();
        InputDevices.GetDevicesWithCharacteristics(chars, _devices);
        for (int i = 0; i < _devices.Count; i++)
            if (_devices[i].TryGetFeatureValue(CommonUsages.devicePosition, out position))
                return true;
        position = Vector3.zero;
        return false;
    }

    public static void SendHaptics(bool leftHand, float amplitude, float duration)
    {
        var chars = (leftHand ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right)
                    | InputDeviceCharacteristics.Controller;
        _devices.Clear();
        InputDevices.GetDevicesWithCharacteristics(chars, _devices);
        for (int i = 0; i < _devices.Count; i++)
        {
            if (_devices[i].TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
            {
                _devices[i].SendHapticImpulse(0, amplitude, duration);
                return;
            }
        }
    }

    private static void GetMapping(XRButton button, out InputDeviceCharacteristics chars, out InputFeatureUsage<bool> usage)
    {
        switch (button)
        {
            case XRButton.A:
                chars = InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller;
                usage = CommonUsages.primaryButton;
                return;
            case XRButton.B:
                chars = InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller;
                usage = CommonUsages.secondaryButton;
                return;
            case XRButton.X:
                chars = InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller;
                usage = CommonUsages.primaryButton;
                return;
            case XRButton.Y:
                chars = InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller;
                usage = CommonUsages.secondaryButton;
                return;
            case XRButton.Menu:
                chars = InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller;
                usage = CommonUsages.menuButton;
                return;
            case XRButton.LeftTrigger:
            case XRButton.RightTrigger:
                chars = (button == XRButton.LeftTrigger ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right)
                        | InputDeviceCharacteristics.Controller;
                usage = CommonUsages.triggerButton;
                return;
            default:
                chars = 0;
                usage = default;
                return;
        }
    }
}
