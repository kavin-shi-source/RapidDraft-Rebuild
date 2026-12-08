using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace RapidDraft.Branding;

/// <summary>Window decoration is optional and must not prevent construction of a WPF window.</summary>
internal static class WindowBranding
{
    public static void TryApply(Window window)
    {
        foreach (string asset in new[] { "3AD.png", "3AD.ico" })
        {
            try
            {
                window.Icon = Load(window, asset);
                return;
            }
            catch (Exception ex)
            {
                try
                {
                    File.AppendAllText(Path.Combine(Path.GetTempPath(), "3AD-startup.log"),
                        $"{DateTimeOffset.Now:O} Icon fallback ({asset}): {ex}{Environment.NewLine}");
                }
                catch { /* An unavailable diagnostic file cannot prevent startup. */ }
            }
        }
        // Leave the default system/executable icon in place.
    }

    public static void VerifyAssets(Window window)
    {
        if (window.Icon == null)
            throw new InvalidOperationException("No 3AD window icon was loaded.");
        foreach (string asset in new[] { "3AD.png", "3AD.ico" })
        {
            var frame = Load(window, asset);
            if (frame.PixelWidth <= 0 || frame.PixelHeight <= 0)
                throw new InvalidDataException("Invalid branding image: " + asset);
        }
    }

    private static BitmapFrame Load(Window window, string asset)
    {
        string assembly = window.GetType().Assembly.GetName().Name!;
        var uri = new Uri($"pack://application:,,,/{assembly};component/Assets/{asset}", UriKind.Absolute);
        var resource = Application.GetResourceStream(uri)
            ?? throw new FileNotFoundException("Embedded icon not found.", asset);
        using var stream = resource.Stream;
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }
}
