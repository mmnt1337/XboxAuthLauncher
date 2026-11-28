using System.Net;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace XboxAuthLauncher;

internal static class SmokeTests
{
    public static int Run()
    {
        try
        {
            const string state = "test-state";
            Check(OAuth.TryReadCallback(OAuth.Redirect + "#access_token=fake%2Btoken%3D&state=" + state, state, out var token) && token == "fake+token=", "OAuth callback decoding");
            Check(!OAuth.TryReadCallback("https://login.live.com.evil.invalid/oauth20_desktop.srf#access_token=bad&state=" + state, state, out _), "Reject foreign callback host");
            Check(!OAuth.TryReadCallback("http://login.live.com/oauth20_desktop.srf#access_token=bad&state=" + state, state, out _), "Reject insecure callback");
            Check(!OAuth.TryReadCallback("https://login.live.com/ppsecure/post.srf", state, out _), "Keep intermediate confirmation pages open");
            ExpectFailure(() => OAuth.TryReadCallback(OAuth.Redirect + "#access_token=fake&state=wrong", state, out _), "Reject mismatched state");
            ExpectFailure(() => OAuth.TryReadCallback(OAuth.Redirect + "#access_token=fake&state=" + state + "&state=" + state, state, out _), "Reject duplicate callback fields");
            Check(OAuth.IsAllowedNavigation("https://account.live.com/proofs/")
                && OAuth.IsAllowedNavigation("https://login.microsoftonline.com/common/")
                && !OAuth.IsAllowedNavigation("https://login.live.com.evil.invalid/")
                && !OAuth.IsAllowedNavigation("https://evil.live.com@attacker.invalid/")
                && !OAuth.IsAllowedNavigation("http://login.live.com/"), "Microsoft navigation boundary");

            var handler = new FakeXboxHandler();
            using var http = new HttpClient(handler);
            var result = new XboxApi(http).ExchangeAsync("fake-ms-token", "rp://game.example.invalid/", _ => { }, CancellationToken.None).GetAwaiter().GetResult();
            Check(handler.Calls == 3 && result == new XboxSession("XBL3.0 x=fake-hash;fake-game-token", "123456", "Test Player"), "Microsoft-to-Xbox-to-game/profile exchange");
            var game = new GameConfig(@"C:\Games\Example", @"C:\Games\Example\Binaries\Game.exe", "", "rp://game.example.invalid/");
            var start = GameLauncher.BuildStartInfo(game, result, 123);
            Check(!start.UseShellExecute && start.WorkingDirectory == game.Root
                && start.Environment["online-fix-xbox"] == result.Header
                && start.Environment["online-fix-userid"] == result.UserId
                && start.Environment["online-fix-displayname"] == result.DisplayName
                && start.Environment["online-fix-xbox-launcher"] == "123", "Original launcher environment contract");
            using var denied = new HttpClient(new DeniedXboxHandler());
            try
            {
                new XboxApi(denied).ExchangeAsync("fake-ms-token", game.RelyingParty, _ => { }, CancellationToken.None).GetAwaiter().GetResult();
                throw new InvalidOperationException("Denied response unexpectedly succeeded");
            }
            catch (LoginFailure failure)
            {
                Check(failure.Message.Contains("401") && failure.Message.Contains("2148916233") && !failure.Message.Contains("SECRET"), "Only HTTP/XErr codes enter errors");
            }
            using var malformed = new HttpClient(new MalformedXboxHandler());
            ExpectFailure(() => new XboxApi(malformed).ExchangeAsync("fake", game.RelyingParty, _ => { }, CancellationToken.None).GetAwaiter().GetResult(), "Malformed Xbox profile is a readable failure");
            CheckWindowAndSettings();
            CheckLocalizationAndPortability();
            Console.WriteLine("PASS: authentication, launch contract, window/settings migration, localization, English diagnostics and portable configuration (synthetic data only).");
            return 0;
        }
        catch (Exception error)
        {
            Console.WriteLine("FAIL: " + error.Message);
            return 1;
        }
    }

    private static void Check(bool condition, string name) { if (!condition) throw new InvalidOperationException(name); }
    private static void ExpectFailure(Action action, string name)
    {
        try { action(); }
        catch (LoginFailure) { return; }
        throw new InvalidOperationException(name);
    }

    private static void CheckWindowAndSettings()
    {
        var area = new Rectangle(0, 0, 1920, 1080);
        var saved = new WindowPlacement(9000, -9000, 800, 600, true);
        var fit = saved.Fit(area, new(560, 540), 144);
        Check(area.Contains(fit) && fit.Size == new Size(1200, 900), "DPI scale and disconnected-monitor recovery");
        var tiny = new WindowPlacement(0, 0, -10, int.MaxValue, false).Fit(new(0, 0, 500, 400), new(560, 540), 96);
        Check(tiny == new Rectangle(0, 0, 500, 400), "Corrupt bounds stay within a small screen");
        string directory = Path.Combine(Path.GetTempPath(), "XboxAuthLauncher-tests-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "settings.json");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(path, "{\"RememberMe\":false}");
            var legacy = SessionSettings.LoadFrom(path);
            Check(!legacy.RememberMe && legacy.Window == null, "Existing RememberMe setting migrates without loss");
            var updated = legacy with { Window = saved, Language = "en" };
            Check(updated.SaveTo(path) && SessionSettings.LoadFrom(path) == updated, "Atomic window/settings roundtrip");
            File.WriteAllText(path, "broken-json");
            Check(SessionSettings.LoadFrom(path) == new SessionSettings(), "Corrupt settings recover");
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(directory, false);
        }
    }

    private static void CheckLocalizationAndPortability()
    {
        Check(L.Resolve(null, CultureInfo.GetCultureInfo("ru-RU")) == "ru"
            && L.Resolve(null, CultureInfo.GetCultureInfo("de-DE")) == "en"
            && L.Resolve(null, CultureInfo.GetCultureInfo("uk-UA")) == "en"
            && L.Resolve("en", CultureInfo.GetCultureInfo("ru-RU")) == "en"
            && L.Resolve("ru", CultureInfo.GetCultureInfo("en-US")) == "ru", "Language detection and manual overrides");
        foreach (var id in Enum.GetValues<Message>())
        {
            L.SetMode("ru");
            Check(!string.IsNullOrWhiteSpace(L.Text(id, "test", 401, "test")), "Russian catalog completeness");
            Check(!L.English(id, "test", 401, "test").Any(c => c is >= '\u0400' and <= '\u04ff'), "English diagnostic catalog");
        }
        var failure = new LoginFailure(Message.StateMismatch);
        Check(failure.Detail.Text != failure.Message && failure.Message == failure.Detail.English, "UI and log language stay independent");
        L.SetMode("en");
        Check(failure.Detail.Text == failure.Message && OAuth.AuthorizeUrl("fake").Contains("locale=en-US", StringComparison.Ordinal), "English UI and Microsoft locale");
        L.SetMode("ru");
        Check(OAuth.AuthorizeUrl("fake").Contains("locale=ru-RU", StringComparison.Ordinal), "Russian Microsoft locale");

        string directory = Path.Combine(Path.GetTempPath(), "XboxAuthLauncher-config-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string exe = Path.Combine(directory, "Game.exe");
        string config = Path.Combine(directory, "OnlineFix.json");
        try
        {
            File.WriteAllText(exe, "synthetic-never-executed");
            foreach (var service in new[] { "rp://game.example.invalid/", "https://service.example.invalid/" })
            {
                File.WriteAllText(config, JsonSerializer.Serialize(new { exe = "Game.exe", arguments = "-example", sendToken = false, photonIntegration = false, relyingProvider = service }));
                var loaded = GameConfig.Load(directory);
                Check(loaded.Exe == exe && loaded.RelyingParty == service && loaded.Arguments == "-example", "Generic relyingProvider and executable");
                Check(GameConfig.FindRoot([], directory, Path.GetTempPath()) == directory, "Portable sibling configuration");
            }
            File.WriteAllText(config, JsonSerializer.Serialize(new { exe = "Game.exe", arguments = "", sendToken = true, photonIntegration = false, relyingProvider = "rp://game.example.invalid/" }));
            ExpectFailure(() => GameConfig.Load(directory), "Unsupported token transport is rejected before sign-in");
            File.WriteAllText(config, JsonSerializer.Serialize(new { exe = "Game.exe", arguments = "", sendToken = false, photonIntegration = true, relyingProvider = "rp://game.example.invalid/" }));
            ExpectFailure(() => GameConfig.Load(directory), "Photon configuration is rejected before sign-in");
        }
        finally
        {
            File.Delete(config);
            File.Delete(exe);
            Directory.Delete(directory, false);
            L.SetMode(null);
        }
    }

    private sealed class FakeXboxHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var c = json.RootElement;
            Check(request.Method == HttpMethod.Post, "POST contract");
            if (Calls == 1)
            {
                Check(request.RequestUri!.AbsoluteUri == "https://user.auth.xboxlive.com/user/authenticate"
                    && request.Headers.GetValues("x-xbl-contract-version").Single() == "0"
                    && c.GetProperty("Properties").GetProperty("RpsTicket").GetString() == "fake-ms-token", "Original RPS ticket contract");
                return Ok(new { Token = "fake-user-token" });
            }
            Check(request.RequestUri!.AbsoluteUri == "https://xsts.auth.xboxlive.com/xsts/authorize"
                && request.Headers.GetValues("x-xbl-contract-version").Single() == "1"
                && c.GetProperty("Properties").GetProperty("UserTokens")[0].GetString() == "fake-user-token", "XSTS contract");
            if (Calls == 2)
            {
                Check(c.GetProperty("RelyingParty").GetString() == "rp://game.example.invalid/" && !c.GetProperty("Properties").TryGetProperty("OptionalDisplayClaims", out _), "Game relying party");
                return Ok(new { Token = "fake-game-token", DisplayClaims = new { xui = new[] { new { uhs = "fake-hash" } } } });
            }
            Check(Calls == 3 && c.GetProperty("RelyingParty").GetString() == "http://xboxlive.com"
                && c.GetProperty("Properties").GetProperty("OptionalDisplayClaims").GetArrayLength() == 3, "Profile claims contract");
            return Ok(new { Token = "fake-profile-token", DisplayClaims = new { xui = new[] { new { xid = "123456", gtg = "Test Player" } } } });
        }
        private static HttpResponseMessage Ok(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body, options: new JsonSerializerOptions()) };
    }

    private sealed class DeniedXboxHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = JsonContent.Create(new { XErr = 2148916233UL, Token = "SECRET" }, options: new JsonSerializerOptions()) });
    }

    private sealed class MalformedXboxHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = JsonContent.Create(new { Token = "fake", DisplayClaims = new { xui = Array.Empty<object>() } }) });
    }
}
