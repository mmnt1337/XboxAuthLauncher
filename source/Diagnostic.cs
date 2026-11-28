namespace XboxAuthLauncher;

internal static class Diagnostic
{
    public static string PathName => Path.Combine(SessionSettings.DataRoot, "diagnostic.log");
    public static void Write(UiText message) => WriteEnglish(message.English);
    public static void WriteEnglish(string safeMessage)
    {
        try
        {
            Directory.CreateDirectory(SessionSettings.DataRoot);
            if (File.Exists(PathName) && new FileInfo(PathName).Length > 128 * 1024) File.WriteAllText(PathName, "");
            File.AppendAllText(PathName, DateTimeOffset.Now.ToString("o") + " " + safeMessage + Environment.NewLine);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
