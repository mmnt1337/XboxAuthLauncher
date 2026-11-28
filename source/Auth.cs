using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace XboxAuthLauncher;

internal sealed class LoginFailure(Message id, params object[] args) : Exception(L.English(id, args))
{
    public UiText Detail { get; } = new(id, args);
}
internal sealed record GameConfig(string Root, string Exe, string Arguments, string RelyingParty)
{
    public static string FindRoot(string[] args, string baseDirectory, string currentDirectory)
    {
        int index = Array.IndexOf(args, "--game-dir");
        if (index >= 0)
            return index + 1 < args.Length ? Path.GetFullPath(args[index + 1]) : throw new LoginFailure(Message.GameDirMissing);
        var candidates = new[] { baseDirectory, Path.GetFullPath(Path.Combine(baseDirectory, "..")), currentDirectory };
        return candidates.FirstOrDefault(path => File.Exists(Path.Combine(path, "OnlineFix.json")))
            ?? throw new LoginFailure(Message.ConfigNotFound);
    }
    public static GameConfig Load(string root)
    {
        try { return Read(root); }
        catch (JsonException) { throw new LoginFailure(Message.ConfigInvalidJson); }
        catch (IOException) { throw new LoginFailure(Message.ConfigReadFailed); }
        catch (UnauthorizedAccessException) { throw new LoginFailure(Message.ConfigAccessDenied); }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException or ArgumentException or NotSupportedException)
        { throw new LoginFailure(Message.ConfigInvalid); }
    }

    private static GameConfig Read(string root)
    {
        root = Path.GetFullPath(root);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "OnlineFix.json")));
        var c = doc.RootElement;
        if (c.GetProperty("sendToken").GetBoolean() || c.GetProperty("photonIntegration").GetBoolean())
            throw new LoginFailure(Message.UnsupportedMode);
        var relyingParty = c.GetProperty("relyingProvider").GetString() ?? "";
        if (!Uri.TryCreate(relyingParty, UriKind.Absolute, out var service) || string.IsNullOrEmpty(service.Host)
            || service.UserInfo.Length != 0 || service.Fragment.Length != 0 || service.Scheme is not ("rp" or "http" or "https"))
            throw new LoginFailure(Message.InvalidRelyingParty);
        var exe = Path.GetFullPath(Path.Combine(root, c.GetProperty("exe").GetString() ?? ""));
        if (!exe.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || !File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new LoginFailure(Message.ExeMissing);
        return new(root, exe, c.GetProperty("arguments").GetString() ?? "", relyingParty);
    }
}

internal static class OAuth
{
    public static bool IsAllowedNavigation(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0) return false;
        string[] domains = ["live.com", "microsoft.com", "microsoftonline.com", "msauth.net", "msftauth.net"];
        return domains.Any(domain => uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));
    }
    public const string Redirect = "https://login.live.com/oauth20_desktop.srf";
    public static string NewState() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string AuthorizeUrl(string state) =>
        "https://login.live.com/oauth20_authorize.srf?client_id=00000000481CD882"
        + "&redirect_uri=" + Uri.EscapeDataString(Redirect)
        + "&scope=" + Uri.EscapeDataString("service::user.auth.xboxlive.com::MBI_SSL")
        + "&display=touch&response_type=token&locale=" + L.MicrosoftLocale + "&state=" + Uri.EscapeDataString(state);

    // Only admit the expected top-level HTTPS callback and its matching anti-CSRF state.
    // Never return, display, or log the complete callback URL.
    public static bool TryReadCallback(string url, string expectedState, out string? token)
    {
        token = null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || !uri.Host.Equals("login.live.com", StringComparison.OrdinalIgnoreCase)
            || uri.AbsolutePath != "/oauth20_desktop.srf" || !uri.IsDefaultPort || uri.UserInfo.Length != 0)
            return false;
        var values = Parse(uri.Fragment.TrimStart('#'));
        if (values.Count == 0) values = Parse(uri.Query.TrimStart('?'));
        if (values.Count == 0) return false;
        if (!values.TryGetValue("state", out var state) || !CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(state), System.Text.Encoding.UTF8.GetBytes(expectedState)))
            throw new LoginFailure(Message.StateMismatch);
        if (values.ContainsKey("error"))
            throw new LoginFailure(Message.SignInDeclined);
        if (!values.TryGetValue("access_token", out token) || string.IsNullOrWhiteSpace(token))
            throw new LoginFailure(Message.TokenMissing);
        return true;
    }

    private static Dictionary<string, string> Parse(string value)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in value.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            var key = Uri.UnescapeDataString(pair[0].Replace("+", " "));
            if (!result.TryAdd(key, pair.Length == 2 ? Uri.UnescapeDataString(pair[1].Replace("+", " ")) : ""))
                throw new LoginFailure(Message.AmbiguousCallback);
        }
        return result;
    }
}

internal sealed record XboxSession(string Header, string UserId, string DisplayName);

internal sealed class XboxApi(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOptions = new();
    public async Task<XboxSession> ExchangeAsync(string accessToken, string relyingParty, Action<UiText> status, CancellationToken ct)
    {
        status(new(Message.UserToken));
        using var user = await PostAsync("https://user.auth.xboxlive.com/user/authenticate", 0, new
        {
            RelyingParty = "http://auth.xboxlive.com", TokenType = "JWT",
            Properties = new { AuthMethod = "RPS", SiteName = "user.auth.xboxlive.com", RpsTicket = accessToken }
        }, "Xbox User", ct);
        var userToken = Required(user.RootElement, "Token");

        status(new(Message.GameToken));
        using var game = await XstsAsync(userToken, relyingParty, false, ct);
        var gameToken = Required(game.RootElement, "Token");
        var hash = Required(Claims(game.RootElement), "uhs");

        status(new(Message.ProfileToken));
        using var profile = await XstsAsync(userToken, "http://xboxlive.com", true, ct);
        var claims = Claims(profile.RootElement);
        return new("XBL3.0 x=" + hash + ";" + gameToken, Required(claims, "xid"), Required(claims, "gtg"));
    }

    private Task<JsonDocument> XstsAsync(string token, string relyingParty, bool profile, CancellationToken ct)
    {
        var properties = new Dictionary<string, object> { ["UserTokens"] = new[] { token }, ["SandboxId"] = "RETAIL" };
        if (profile) properties["OptionalDisplayClaims"] = new[] { "mgt", "mgs", "umg" };
        return PostAsync("https://xsts.auth.xboxlive.com/xsts/authorize", 1,
            new { RelyingParty = relyingParty, TokenType = "JWT", Properties = properties }, profile ? "Xbox Profile" : "Xbox Game", ct);
    }

    private async Task<JsonDocument> PostAsync(string url, int contract, object body, string stage, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body, options: JsonOptions) };
        request.Headers.Add("x-xbl-contract-version", contract.ToString(CultureInfo.InvariantCulture));
        using var response = await http.SendAsync(request, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            string? code = null;
            try
            {
                using var error = JsonDocument.Parse(json);
                if (error.RootElement.TryGetProperty("XErr", out var xerr) && xerr.TryGetUInt64(out var number)) code = number.ToString(CultureInfo.InvariantCulture);
            }
            catch (JsonException) { }
            // The service body can contain authentication data. Only numeric codes may leave this method.
            var detail = code is null ? "" : ", XErr=" + code;
            throw new LoginFailure(code == "2148916233" ? Message.ServiceNeedsProfile : Message.ServiceHttpError,
                stage, (int)response.StatusCode, detail);
        }
        try { return JsonDocument.Parse(json); }
        catch (JsonException) { throw new LoginFailure(Message.ServiceInvalidJson, stage); }
    }

    private static string Required(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(value.GetString()))
            throw new LoginFailure(Message.IncompleteAuth);
        return value.GetString()!;
    }

    private static JsonElement Claims(JsonElement root)
    {
        if (root.TryGetProperty("DisplayClaims", out var display) && display.ValueKind == JsonValueKind.Object
            && display.TryGetProperty("xui", out var users) && users.ValueKind == JsonValueKind.Array && users.GetArrayLength() > 0
            && users[0].ValueKind == JsonValueKind.Object) return users[0];
        throw new LoginFailure(Message.MissingProfile);
    }
}

internal static class GameLauncher
{
    public static bool IsRunning(GameConfig game)
    {
        bool found = false;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(game.Exe)))
        {
            using (process)
            {
                try
                {
                    found |= string.Equals(process.MainModule?.FileName, game.Exe, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
            }
        }
        return found;
    }
    public static ProcessStartInfo BuildStartInfo(GameConfig game, XboxSession session, int launcherPid)
    {
        var start = new ProcessStartInfo(game.Exe) { UseShellExecute = false, WorkingDirectory = game.Root, Arguments = game.Arguments };
        start.Environment["online-fix-xbox"] = session.Header;
        start.Environment["online-fix-userid"] = session.UserId;
        start.Environment["online-fix-displayname"] = session.DisplayName;
        start.Environment["online-fix-xbox-launcher"] = launcherPid.ToString(CultureInfo.InvariantCulture);
        return start;
    }
}
