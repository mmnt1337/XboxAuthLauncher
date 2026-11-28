using System.Text.Json;

namespace XboxAuthLauncher;

internal sealed record WindowPlacement(int X, int Y, int Width, int Height, bool Maximized, int Dpi = 96)
{
    // A disconnected monitor must not strand the window off-screen.
    public Rectangle Fit(Rectangle workArea, Size minimum, int currentDpi)
    {
        double scale = (double)currentDpi / Math.Clamp(Dpi, 48, 768);
        int width = (int)Math.Clamp(Width * scale, Math.Min(minimum.Width, workArea.Width), workArea.Width);
        int height = (int)Math.Clamp(Height * scale, Math.Min(minimum.Height, workArea.Height), workArea.Height);
        return new(Math.Clamp(X, workArea.Left, workArea.Right - width),
            Math.Clamp(Y, workArea.Top, workArea.Bottom - height), width, height);
    }
}

internal sealed record SessionSettings(bool RememberMe = true, WindowPlacement? Window = null, string Language = "")
{
    public static string DataRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XboxAuthLauncher");
    // Reuse the existing WebView2 user-data location to preserve the signed-in session byte-for-byte.
    private static string LegacyRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Payday3BrowserLogin");
    public static string BrowserFolder => Directory.Exists(Path.Combine(LegacyRoot, "WebView2"))
        ? Path.Combine(LegacyRoot, "WebView2") : Path.Combine(DataRoot, "WebView2");
    public static string ProfileName(bool remember) => remember ? "Remembered" : "OneTime";
    private static string SettingsPath => Path.Combine(DataRoot, "settings.json");
    public static SessionSettings Load() => LoadFrom(File.Exists(SettingsPath) ? SettingsPath : Path.Combine(LegacyRoot, "settings.json"));
    internal static SessionSettings LoadFrom(string path)
    {
        try { return JsonSerializer.Deserialize<SessionSettings>(File.ReadAllText(path)) ?? new(); }
        catch (IOException) { return new(); }
        catch (UnauthorizedAccessException) { return new(); }
        catch (JsonException) { return new(); }
    }
    public bool Save() => SaveTo(SettingsPath);
    internal bool SaveTo(string path)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(this));
            File.Move(temporary, path, true);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
