using System;
using System.Collections.Generic;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static readonly Dictionary<string, string> KeyMap = BuildKeyMap();

    public bool RenderThreadMode { get; set; }

    internal volatile InputStateSnapshot LatestInputSnapshot;

    private float pendingMouseX = 960f;
    private float pendingMouseY = 540f;
    private float pendingWheelDelta;
    private readonly bool[] pendingButtons = new bool[3];
    private readonly bool[] pendingDownEdges = new bool[3];
    private readonly bool[] pendingUpEdges = new bool[3];
    private readonly HashSet<string> pendingKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> pendingKeyDownEdges = new(StringComparer.Ordinal);
    private readonly HashSet<string> pendingKeyUpEdges = new(StringComparer.Ordinal);
    private List<(string Key, bool Down, char Character)> pendingKeyEvents = new();

    private static Dictionary<string, string> BuildKeyMap()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        for (char c = 'A'; c <= 'Z'; c++)
        {
            map[c.ToString()] = c.ToString();
        }

        for (int d = 0; d <= 9; d++)
        {
            map["D" + d] = "Alpha" + d;
            map["NumPad" + d] = "Keypad" + d;
        }

        map["Space"] = "Space";
        map["Escape"] = "Escape";
        map["Enter"] = "Return";
        map["KeypadEnter"] = "KeypadEnter";
        map["Tab"] = "Tab";
        map["Backspace"] = "Backspace";
        map["Delete"] = "Delete";
        map["Insert"] = "Insert";
        map["Home"] = "Home";
        map["End"] = "End";
        map["PageUp"] = "PageUp";
        map["PageDown"] = "PageDown";
        map["Up"] = "UpArrow";
        map["Down"] = "DownArrow";
        map["Left"] = "LeftArrow";
        map["Right"] = "RightArrow";
        map["LeftShift"] = "LeftShift";
        map["RightShift"] = "RightShift";
        map["LeftControl"] = "LeftControl";
        map["RightControl"] = "RightControl";
        map["LeftAlt"] = "LeftAlt";
        map["RightAlt"] = "RightAlt";
        map["Minus"] = "Minus";
        map["Plus"] = "Plus";
        map["Comma"] = "Comma";
        map["Period"] = "Period";
        map["Slash"] = "Slash";
        map["BackSlash"] = "Backslash";
        map["Semicolon"] = "Semicolon";
        map["Apostrophe"] = "Quote";
        map["LeftBracket"] = "LeftBracket";
        map["RightBracket"] = "RightBracket";
        for (int f = 1; f <= 12; f++)
        {
            map["F" + f] = "F" + f;
        }

        return map;
    }

    private void CaptureInput()
    {
        var mouse = window.MouseState;
        if (RenderThreadMode)
        {
            pendingMouseX = mouse.X;
            pendingMouseY = mouse.Y;
            return;
        }

        InputState.MouseX = mouse.X;
        InputState.MouseY = mouse.Y;
    }

    internal InputStateSnapshot PublishPendingInput()
    {
        var snapshot = new InputStateSnapshot
        {
            MouseX = pendingMouseX,
            MouseY = pendingMouseY,
            WheelDelta = pendingWheelDelta,
            Buttons = (bool[])pendingButtons.Clone(),
            DownEdges = (bool[])pendingDownEdges.Clone(),
            UpEdges = (bool[])pendingUpEdges.Clone(),
            Keys = new HashSet<string>(pendingKeys, StringComparer.Ordinal),
            KeyDownEdges = new HashSet<string>(pendingKeyDownEdges, StringComparer.Ordinal),
            KeyUpEdges = new HashSet<string>(pendingKeyUpEdges, StringComparer.Ordinal),
            PendingKeyEvents = pendingKeyEvents
        };
        pendingKeyEvents = new List<(string Key, bool Down, char Character)>();
        pendingWheelDelta = 0f;
        Array.Clear(pendingDownEdges);
        Array.Clear(pendingUpEdges);
        pendingKeyDownEdges.Clear();
        pendingKeyUpEdges.Clear();
        LatestInputSnapshot = snapshot;
        return snapshot;
    }

    private void OnMouseMoveEvent(OpenTK.Windowing.Common.MouseMoveEventArgs args)
    {
        if (RenderThreadMode)
        {
            pendingMouseX = args.X;
            pendingMouseY = args.Y;
            return;
        }

        InputState.MouseX = args.X;
        InputState.MouseY = args.Y;
    }

    private void OnMouseButtonEvent(OpenTK.Windowing.Common.MouseButtonEventArgs args)
    {
        int index = args.Button switch
        {
            OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Left => 0,
            OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Right => 1,
            OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Middle => 2,
            _ => -1
        };
        if (index < 0)
        {
            return;
        }

        bool down = args.Action == OpenTK.Windowing.GraphicsLibraryFramework.InputAction.Press;
        bool[] buttons = RenderThreadMode ? pendingButtons : InputState.Buttons;
        bool[] downEdges = RenderThreadMode ? pendingDownEdges : InputState.DownEdges;
        bool[] upEdges = RenderThreadMode ? pendingUpEdges : InputState.UpEdges;
        if (down == buttons[index])
        {
            return;
        }

        buttons[index] = down;
        if (down)
        {
            downEdges[index] = true;
        }
        else
        {
            upEdges[index] = true;
        }
    }

    private void OnMouseWheelEvent(OpenTK.Windowing.Common.MouseWheelEventArgs args)
    {
        if (RenderThreadMode)
        {
            pendingWheelDelta += args.OffsetY;
            return;
        }

        InputState.WheelDelta += args.OffsetY;
    }

    private void OnKeyEvent(OpenTK.Windowing.Common.KeyboardKeyEventArgs args, bool down)
    {
        if (!KeyMap.TryGetValue(args.Key.ToString(), out string unity))
        {
            return;
        }

        HashSet<string> keys = RenderThreadMode ? pendingKeys : InputState.Keys;
        HashSet<string> keyDownEdges = RenderThreadMode ? pendingKeyDownEdges : InputState.KeyDownEdges;
        HashSet<string> keyUpEdges = RenderThreadMode ? pendingKeyUpEdges : InputState.KeyUpEdges;
        List<(string Key, bool Down, char Character)> pendingEvents = RenderThreadMode ? pendingKeyEvents : InputState.PendingKeyEvents;
        if (down)
        {
            if (keys.Add(unity))
            {
                keyDownEdges.Add(unity);
                pendingEvents.Add((unity, true, '\0'));
            }
        }
        else
        {
            if (keys.Remove(unity))
            {
                keyUpEdges.Add(unity);
                pendingEvents.Add((unity, false, '\0'));
            }
        }
    }

    private void OnTextInputEvent(OpenTK.Windowing.Common.TextInputEventArgs args)
    {
        string text = args.AsString;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        List<(string Key, bool Down, char Character)> pendingEvents = RenderThreadMode ? pendingKeyEvents : InputState.PendingKeyEvents;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (char.IsControl(ch))
            {
                continue;
            }

            bool attached = false;
            if (pendingEvents.Count > 0)
            {
                var last = pendingEvents[^1];
                if (last.Down && last.Character == '\0' && !string.IsNullOrEmpty(last.Key))
                {
                    pendingEvents[^1] = (last.Key, true, ch);
                    attached = true;
                }
            }

            if (!attached)
            {
                pendingEvents.Add(("", true, ch));
            }
        }
    }
}
