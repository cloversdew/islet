using System;
using System.IO;
using Microsoft.Win32;

namespace DynamicIsland;

internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Islet";

    private static string? ExePath
    {
        get
        {
            string? path = Environment.ProcessPath;
            bool isIslet = path is not null
                && Path.GetFileNameWithoutExtension(path).Equals("Islet", StringComparison.OrdinalIgnoreCase);
            return isIslet ? path : null;
        }
    }

    public static bool Available => ExePath is not null;

    public static bool Enabled
    {
        get
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
                return ExePath is { } path
                    && key?.GetValue(ValueName) is string command
                    && command.Trim('"').Equals(path, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool Set(bool enabled)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (!enabled) key.DeleteValue(ValueName, throwOnMissingValue: false);
            else if (ExePath is { } path) key.SetValue(ValueName, $"\"{path}\"");
            else return false;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
