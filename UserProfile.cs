using System;
using System.Security.Principal;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace DynamicIsland;

internal static class UserProfile
{
    private static readonly Lazy<ImageSource?> LazyPicture = new(LoadPicture);

    public static string Name => Environment.UserName;

    public static string Machine => Environment.MachineName;

    public static string Initial => Name.Length > 0 ? Name[..1] : "";

    public static ImageSource? Picture => LazyPicture.Value;

    private static ImageSource? LoadPicture()
    {
        try
        {
            string? sid = WindowsIdentity.GetCurrent().User?.Value;
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid);
            string? path = (key?.GetValue("Image192") ?? key?.GetValue("Image240") ?? key?.GetValue("Image448")) as string;
            if (string.IsNullOrEmpty(path)) return null;

            var picture = new BitmapImage();
            picture.BeginInit();
            picture.UriSource = new Uri(path);
            picture.DecodePixelWidth = 96;
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.EndInit();
            picture.Freeze();
            return picture;
        }
        catch
        {
            return null;
        }
    }
}
