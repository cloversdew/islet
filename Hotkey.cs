using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace DynamicIsland;

// A keyboard shortcut that works whatever app is in front, written as text such as "Ctrl+Alt+F10".
internal static class Hotkey
{
    public const int WM_HOTKEY = 0x0312;

    private const uint MOD_ALT = 1;
    private const uint MOD_CONTROL = 2;
    private const uint MOD_SHIFT = 4;
    private const uint MOD_NOREPEAT = 0x4000;

    public static bool IsModifier(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System or Key.None;

    // A shortcut needs Ctrl or Alt, so that it can't swallow a key people type with.
    public static bool IsUsable(ModifierKeys modifiers, Key key) =>
        !IsModifier(key) && (modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0;

    public static string Format(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(key is >= Key.D0 and <= Key.D9 ? ((int)(key - Key.D0)).ToString() : key.ToString());
        return string.Join("+", parts);
    }

    public static bool TryParse(string? text, out ModifierKeys modifiers, out Key key)
    {
        modifiers = ModifierKeys.None;
        key = Key.None;
        if (string.IsNullOrWhiteSpace(text)) return false;

        string[] parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (i < parts.Length - 1)
            {
                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Control;
                else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Alt;
                else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Shift;
                else return false;
            }
            else if (part.Length == 1 && char.IsDigit(part[0]))
            {
                key = Key.D0 + (part[0] - '0');
            }
            else if (!Enum.TryParse(part, ignoreCase: true, out key) || !Enum.IsDefined(key))
            {
                return false;
            }
        }

        return IsUsable(modifiers, key);
    }

    public static bool Register(IntPtr window, int id, ModifierKeys modifiers, Key key)
    {
        uint flags = MOD_NOREPEAT;
        if (modifiers.HasFlag(ModifierKeys.Control)) flags |= MOD_CONTROL;
        if (modifiers.HasFlag(ModifierKeys.Alt)) flags |= MOD_ALT;
        if (modifiers.HasFlag(ModifierKeys.Shift)) flags |= MOD_SHIFT;

        int code = KeyInterop.VirtualKeyFromKey(key);
        return code != 0 && RegisterHotKey(window, id, flags, (uint)code);
    }

    public static void Unregister(IntPtr window, int id) => UnregisterHotKey(window, id);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr window, int id);
}
