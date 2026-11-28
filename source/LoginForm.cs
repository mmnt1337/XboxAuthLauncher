using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace XboxAuthLauncher;

internal enum LoginPhase { Home, Preparing, Browser, Exchanging, Running, Finished, Failed }

internal sealed partial class LoginForm : Form
{
    private readonly GameConfig game;
    private readonly bool smoke;
    private readonly bool testing;
    private readonly string? probe;
    private readonly string[] args;
    private readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };
    private SessionSettings settings;
    private CancellationTokenSource? attempt;
    private WebView2? web;
    private LoginPhase phase;
    private int generation;
    private bool closing;
    private bool wasMaximized;
    public int ResultCode { get; private set; }

    public LoginForm(GameConfig game, string[] args)
    {
        this.game = game;
        this.args = args;
        smoke = args.Contains("--smoke-ui");
        probe = args.FirstOrDefault(x => x.StartsWith("--probe-", StringComparison.Ordinal));
        testing = smoke || probe != null || args.Contains("--ui-check") || args.Contains("--preview-ui");
        settings = SessionSettings.Load();
        L.SetMode(settings.Language);
        bool firstLanguageSelection = settings.Language != L.Mode;
        settings = settings with { Language = L.Mode };
        if (firstLanguageSelection && !testing && !settings.Save()) Diagnostic.WriteEnglish("SETTINGS_WRITE_FAILED on initial language detection");
        BuildLayout();
        remember.Checked = settings.RememberMe;
        UpdateRememberHint();
        ReturnHome();
        Shown += OnShown;
        Resize += (_, _) =>
        {
            if (WindowState != FormWindowState.Minimized) wasMaximized = WindowState == FormWindowState.Maximized;
        };
        if (probe != null || smoke || args.Contains("--ui-check")) { ShowInTaskbar = false; Opacity = 0; }
    }

    protected override bool ShowWithoutActivation => testing;

    private async void OnShown(object? sender, EventArgs e)
    {
        if (!testing) RestoreWindow();
        if (args.Contains("--ui-check")) { RunLayoutChecks(); return; }
        if (smoke || probe != null) await BeginLoginAsync();
    }

    private bool IsCurrent(int id) => !closing && !IsDisposed && id == generation;

    private async Task BeginLoginAsync(bool forgetOnly = false)
    {
        if (phase is LoginPhase.Running or LoginPhase.Preparing or LoginPhase.Exchanging or LoginPhase.Browser) return;
        if (!forgetOnly && !testing && GameLauncher.IsRunning(game))
        {
            Fail(new(Message.GameAlreadyRunning));
            return;
        }
        ResetAttempt();
        int id = generation;
        attempt = new CancellationTokenSource();
        bool saveSession = forgetOnly || (probe != null ? probe.Contains("persist", StringComparison.Ordinal) : !smoke && remember.Checked);
        string state = OAuth.NewState();
        ShowActivity(LoginPhase.Preparing, forgetOnly ? Message.ClearingSession : Message.MicrosoftTitle);
        try
        {
            if (!forgetOnly && !testing)
            {
                settings = settings with { RememberMe = saveSession };
                if (!settings.Save()) SetNotice(new(Message.SettingsFailed));
            }
            var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.White };
            web = view;
            browserHost.Controls.Add(view);
            var environment = await CoreWebView2Environment.CreateAsync(null, SessionSettings.BrowserFolder);
            if (!IsCurrent(id)) return;
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = SessionSettings.ProfileName(saveSession);
            options.IsInPrivateModeEnabled = !saveSession;
            await view.EnsureCoreWebView2Async(environment, options);
            if (!IsCurrent(id)) return;
            var core = view.CoreWebView2;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            if (forgetOnly)
            {
                await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllProfile);
                if (IsCurrent(id))
                {
                    ReturnHome();
                    SetNotice(new(Message.SessionCleared));
                    Diagnostic.WriteEnglish("REMEMBERED_SESSION_CLEARED");
                }
                return;
            }
            if (probe != null) { await ProbeSessionAsync(core); return; }
            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (IsCurrent(id)) host.Text = L.Text(Message.ContinueInWindow);
            };
            core.NavigationStarting += (_, e) =>
            {
                if (!IsCurrent(id) || phase != LoginPhase.Browser) { e.Cancel = true; return; }
                try
                {
                    if (OAuth.TryReadCallback(e.Uri, state, out var token))
                    {
                        e.Cancel = true;
                        phase = LoginPhase.Exchanging;
                        _ = CompleteLoginAsync(token!, id, attempt!.Token);
                    }
                    else if (OAuth.IsAllowedNavigation(e.Uri))
                    {
                        // Display the verified host only: no callback fragment/query in UI or logs.
                        host.Text = new Uri(e.Uri).Host;
                    }
                    else
                    {
                        e.Cancel = true;
                        host.Text = L.Text(Message.UsePassword);
                    }
                }
                catch (LoginFailure error) { e.Cancel = true; _ = FailAfterNavigationAsync(error.Detail, id); }
            };
            core.SourceChanged += (_, _) =>
            {
                if (!IsCurrent(id) || phase != LoginPhase.Browser) return;
                try
                {
                    if (OAuth.TryReadCallback(core.Source, state, out var token))
                    {
                        phase = LoginPhase.Exchanging;
                        core.Stop();
                        _ = CompleteLoginAsync(token!, id, attempt!.Token);
                    }
                }
                catch (LoginFailure error) { _ = FailAfterNavigationAsync(error.Detail, id); }
            };
            core.NavigationCompleted += (_, e) =>
            {
                if (!IsCurrent(id) || phase != LoginPhase.Browser) return;
                if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    _ = FailAfterNavigationAsync(new(Message.PageLoadFailed, e.WebErrorStatus), id);
                    return;
                }
                if (smoke && e.IsSuccess)
                {
                    Diagnostic.WriteEnglish("SMOKE_UI_OK Microsoft page loaded; WebView2 " + environment.BrowserVersionString);
                    Close();
                }
            };
            core.ProcessFailed += (_, _) =>
            {
                if (IsCurrent(id) && phase == LoginPhase.Browser)
                    _ = FailAfterNavigationAsync(new(Message.BrowserClosed), id);
            };
            phase = LoginPhase.Browser;
            ShowPanel(browser);
            host.Text = "login.live.com";
            Diagnostic.WriteEnglish("WebView2 ready; " + (saveSession ? "remembered profile" : "private profile"));
            core.Navigate(OAuth.AuthorizeUrl(state));
        }
        catch (Exception error)
        {
            if (IsCurrent(id)) Fail(new(Message.BrowserInitFailed, error.GetType().Name));
        }
    }

    private async Task FailAfterNavigationAsync(UiText message, int id)
    {
        // WebView2 must not be disposed while it is raising a navigation callback.
        await Task.Yield();
        if (IsCurrent(id)) Fail(message);
    }

    private async Task ForgetSessionAsync() => await BeginLoginAsync(forgetOnly: true);

    private async Task CompleteLoginAsync(string accessToken, int id, CancellationToken ct)
    {
        try
        {
            await Task.Yield();
            if (!IsCurrent(id)) return;
            DisposeBrowser();
            ShowActivity(LoginPhase.Exchanging, Message.XboxTitle, new(Message.UserToken));
            var session = await new XboxApi(http).ExchangeAsync(accessToken, game.RelyingParty, message =>
            {
                if (IsCurrent(id)) { activityBody = message; activityDetail.Text = message.Text; Diagnostic.Write(message); }
            }, ct);
            accessToken = "";
            ct.ThrowIfCancellationRequested();
            if (!IsCurrent(id)) return;
            // Validate again: the installation may have changed while the sign-in page was open.
            var currentGame = GameConfig.Load(game.Root);
            var start = GameLauncher.BuildStartInfo(currentGame, session, Environment.ProcessId);
            Process? child;
            try { child = Process.Start(start); }
            finally { start.Environment.Remove("online-fix-xbox"); }
            session = new("", "", "");
            using var process = child ?? throw new LoginFailure(Message.LaunchFailed);
            ResultCode = 0;
            Diagnostic.WriteEnglish("GAME_STARTED pid=" + process.Id);
            ShowActivity(LoginPhase.Running, Message.RunningTitle, new(Message.KeepOpen));
            WindowState = FormWindowState.Minimized;
            // The original fix requires the launcher PID to remain alive for the game's lifetime.
            await process.WaitForExitAsync(CancellationToken.None);
            Diagnostic.WriteEnglish("GAME_EXIT code=" + process.ExitCode);
            if (!IsCurrent(id)) return;
            WindowState = wasMaximized ? FormWindowState.Maximized : FormWindowState.Normal;
            ShowActivity(LoginPhase.Finished, Message.FinishedTitle);
        }
        catch (OperationCanceledException)
        {
            if (IsCurrent(id)) Fail(new(ct.IsCancellationRequested ? Message.Canceled : Message.Timeout));
        }
        catch (LoginFailure error) { if (IsCurrent(id)) Fail(error.Detail); }
        catch (HttpRequestException) { if (IsCurrent(id)) Fail(new(Message.NetworkFailed)); }
        catch (Exception error) { if (IsCurrent(id)) Fail(new(Message.ExchangeFailed, error.GetType().Name)); }
        finally { accessToken = ""; }
    }

    private void ReturnHome()
    {
        if (phase == LoginPhase.Running) return;
        ResetAttempt();
        phase = LoginPhase.Home;
        ShowPanel(home);
        signIn.Focus();
    }

    private void Fail(UiText message)
    {
        ResetAttempt();
        ResultCode = 1;
        Diagnostic.Write(message);
        ShowActivity(LoginPhase.Failed, Message.ErrorTitle, message);
        if (smoke || probe != null) Close();
    }

    private void ResetAttempt()
    {
        generation++;
        attempt?.Cancel();
        attempt?.Dispose();
        attempt = null;
        DisposeBrowser();
    }

    private void DisposeBrowser()
    {
        if (web == null) return;
        browserHost.Controls.Remove(web);
        web.Dispose();
        web = null;
    }

    private void RestoreWindow()
    {
        var saved = settings.Window;
        saved ??= new(Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height, false, DeviceDpi);
        var work = Screen.FromRectangle(new(saved.X, saved.Y, Math.Clamp(saved.Width, 1, 100000), Math.Clamp(saved.Height, 1, 100000))).WorkingArea;
        MinimumSize = new(Math.Min(MinimumSize.Width, work.Width), Math.Min(MinimumSize.Height, work.Height));
        Bounds = saved.Fit(work, MinimumSize, DeviceDpi);
        if (saved.Maximized) WindowState = FormWindowState.Maximized;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (phase == LoginPhase.Running && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            WindowState = FormWindowState.Minimized;
            return;
        }
        if (!testing)
        {
            var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            settings = settings with { RememberMe = remember.Checked, Window = new(bounds.X, bounds.Y, bounds.Width, bounds.Height, wasMaximized, DeviceDpi) };
            if (!settings.Save()) Diagnostic.WriteEnglish("SETTINGS_WRITE_FAILED");
        }
        closing = true;
        ResetAttempt();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            closing = true;
            ResetAttempt();
            http.Dispose();
            tips.Dispose();
        }
        base.Dispose(disposing);
        if (disposing) foreach (var font in ownedFonts) font.Dispose();
    }

    private void OpenLog()
    {
        try
        {
            if (!File.Exists(Diagnostic.PathName)) Diagnostic.WriteEnglish("Log initialized. Passwords, codes and tokens are not logged.");
            Process.Start(new ProcessStartInfo(Diagnostic.PathName) { UseShellExecute = true });
        }
        catch (Exception error) when (error is IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        { MessageBox.Show(this, L.Text(Message.LogOpenFailed), L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information); }
    }

    private async Task ProbeSessionAsync(CoreWebView2 core)
    {
        const string url = "https://xboxauth-session-probe.invalid/";
        const string name = "XboxAuthSessionPersistenceProbe";
        var manager = core.CookieManager;
        if (probe!.EndsWith("-write", StringComparison.Ordinal))
        {
            var cookie = manager.CreateCookie(name, "synthetic-no-account-data", "xboxauth-session-probe.invalid", "/");
            cookie.Expires = DateTime.UtcNow.AddMinutes(10);
            cookie.IsSecure = true;
            cookie.IsHttpOnly = true;
            manager.AddOrUpdateCookie(cookie);
            if (!(await manager.GetCookiesAsync(url)).Any(x => x.Name == name)) throw new LoginFailure(Message.SyntheticCookieFailed);
        }
        else
        {
            var cookies = await manager.GetCookiesAsync(url);
            bool exists = cookies.Any(x => x.Name == name && x.Value == "synthetic-no-account-data");
            manager.DeleteCookies(name, url);
            if (exists != probe.Contains("persist", StringComparison.Ordinal)) throw new LoginFailure(Message.SyntheticCookieMismatch);
        }
        Diagnostic.WriteEnglish("SESSION_PROBE_OK " + probe + " browserPid=" + core.BrowserProcessId);
        Close();
    }
}
