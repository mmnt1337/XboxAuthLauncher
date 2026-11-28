namespace XboxAuthLauncher;

internal sealed partial class LoginForm
{
    private static readonly Color Canvas = Color.FromArgb(48, 48, 48);
    private static readonly Color Surface = Color.FromArgb(58, 58, 58);
    private static readonly Color Border = Color.FromArgb(80, 80, 80);
    private static readonly Color Ink = Color.FromArgb(240, 240, 240);
    private static readonly Color Muted = Color.FromArgb(180, 180, 180);
    private static readonly Color Accent = Color.FromArgb(0, 120, 196);
    private readonly List<Font> ownedFonts = [];
    private readonly TableLayoutPanel shell = new();
    private readonly Panel content = new();
    private readonly Panel home = new();
    private readonly Panel browser = new();
    private readonly Panel browserHost = new();
    private readonly Panel activity = new();
    private readonly CheckBox remember = new();
    private readonly Label homeHint = new();
    private readonly Label signInTitle = new();
    private readonly ComboBox languageSelector = new();
    private readonly Button logButton = new();
    private readonly Label host = new();
    private readonly Label activityTitle = new();
    private readonly Label activityDetail = new();
    private readonly ProgressBar progress = new();
    private readonly Button signIn = new();
    private readonly Button forget = new();
    private readonly Button primaryAction = new();
    private readonly Button secondaryAction = new();
    private readonly Button cancelLogin = new();
    private readonly ToolTip tips = new();
    private TableLayoutPanel homeTable = null!;
    private TableLayoutPanel activityTable = null!;
    private bool applyingLanguage;
    private Message activityHeading = Message.XboxTitle;
    private UiText? activityBody;
    private UiText? homeNotice;

    private Font UiFont(float size, FontStyle style = FontStyle.Regular)
    {
        var font = new Font("Segoe UI", size, style);
        ownedFonts.Add(font);
        return font;
    }

    private void BuildLayout()
    {
        Text = L.AppName;
        Font = UiFont(10);
        BackColor = Canvas;
        ForeColor = Ink;
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new(480, 420);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new(520, 360);
        DoubleBuffered = true;
        shell.Dock = DockStyle.Fill;
        shell.Padding = new(24, 16, 24, 16);
        shell.ColumnCount = 1;
        shell.RowCount = 2;
        shell.RowStyles.Add(new(SizeType.Percent, 100));
        shell.RowStyles.Add(new(SizeType.AutoSize));
        Controls.Add(shell);
        content.Dock = DockStyle.Fill;
        content.Margin = new(0, 0, 0, 16);
        shell.Controls.Add(content, 0, 0);
        foreach (var panel in new[] { home, activity, browser })
        {
            panel.Dock = DockStyle.Fill;
            panel.BackColor = Canvas;
            content.Controls.Add(panel);
        }
        BuildHome();
        BuildActivity();
        BuildBrowser();
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        footer.RowStyles.Add(new(SizeType.AutoSize));
        languageSelector.DropDownStyle = ComboBoxStyle.DropDownList;
        languageSelector.FlatStyle = FlatStyle.Flat;
        languageSelector.BackColor = Surface;
        languageSelector.ForeColor = Ink;
        languageSelector.Width = 112;
        languageSelector.Margin = Padding.Empty;
        languageSelector.Anchor = AnchorStyles.Left;
        footer.Controls.Add(languageSelector, 0, 0);
        ConfigureButton(logButton, L.Text(Message.Log), false);
        logButton.Click += (_, _) => OpenLog();
        footer.Controls.Add(logButton, 1, 0);
        shell.Controls.Add(footer, 0, 1);
        AcceptButton = signIn;
        remember.CheckedChanged += (_, _) => UpdateRememberHint();
        signIn.Click += async (_, _) => await BeginLoginAsync();
        forget.Click += async (_, _) => await ForgetSessionAsync();
        cancelLogin.Click += (_, _) => ReturnHome();
        primaryAction.Click += async (_, _) =>
        {
            if (phase == LoginPhase.Running) WindowState = FormWindowState.Minimized;
            else await BeginLoginAsync();
        };
        secondaryAction.Click += (_, _) => ReturnHome();
        home.Layout += (_, _) => CenterCard(home, homeTable);
        activity.Layout += (_, _) => CenterCard(activity, activityTable);
        homeHint.TextChanged += (_, _) => homeHint.Visible = homeHint.Text.Length > 0;
        SizeChanged += (_, _) => AdaptLayout();
        languageSelector.SelectedIndexChanged += (_, _) => ChangeLanguage();
        ApplyLocalization();
        AdaptLayout();
    }

    private void BuildHome()
    {
        var table = homeTable = CardTable(home, 5);
        StyleLabel(signInTitle, L.Text(Message.SignInTitle), 16, Ink);
        signInTitle.Margin = new(0, 0, 0, 24);
        table.Controls.Add(signInTitle, 0, 0);
        remember.Text = L.Text(Message.Remember);
        remember.AccessibleName = remember.Text;
        remember.AutoSize = true;
        remember.ForeColor = Ink;
        remember.BackColor = Canvas;
        remember.FlatStyle = FlatStyle.Standard;
        remember.TabIndex = 1;
        remember.Margin = new(0, 0, 0, 12);
        table.Controls.Add(remember, 0, 2);
        ConfigureButton(signIn, L.Text(Message.SignIn), true);
        signIn.TabIndex = 0;
        signIn.Dock = DockStyle.Fill;
        signIn.Margin = new(0, 0, 0, 12);
        table.Controls.Add(signIn, 0, 1);
        ConfigureButton(forget, L.Text(Message.Forget), false);
        forget.TabIndex = 2;
        forget.Anchor = AnchorStyles.Left;
        table.Controls.Add(forget, 0, 3);
        StyleLabel(homeHint, "", 9, Muted);
        homeHint.Visible = false;
        homeHint.Margin = new(0, 16, 0, 0);
        table.Controls.Add(homeHint, 0, 4);
    }

    private void BuildActivity()
    {
        var table = activityTable = CardTable(activity, 5);
        StyleLabel(activityTitle, L.Text(Message.XboxTitle), 16, Ink);
        StyleLabel(activityDetail, "", 10, Muted);
        table.Controls.Add(activityTitle, 0, 0);
        table.Controls.Add(activityDetail, 0, 1);
        progress.Dock = DockStyle.Fill;
        progress.Height = 4;
        progress.Style = ProgressBarStyle.Marquee;
        progress.MarqueeAnimationSpeed = 30;
        progress.Margin = new(0, 12, 0, 20);
        table.Controls.Add(progress, 0, 2);
        ConfigureButton(primaryAction, L.Text(Message.Retry), true);
        primaryAction.Dock = DockStyle.Fill;
        primaryAction.Margin = new(0, 0, 0, 8);
        table.Controls.Add(primaryAction, 0, 3);
        ConfigureButton(secondaryAction, L.Text(Message.Back), false);
        secondaryAction.Anchor = AnchorStyles.Left;
        table.Controls.Add(secondaryAction, 0, 4);
    }

    private void BuildBrowser()
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        table.ColumnStyles.Add(new(SizeType.Percent, 100));
        table.RowStyles.Add(new(SizeType.AutoSize));
        table.RowStyles.Add(new(SizeType.Percent, 100));
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Padding = new(0, 0, 0, 8), Margin = Padding.Empty };
        bar.ColumnStyles.Add(new(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new(SizeType.AutoSize));
        StyleLabel(host, "login.live.com", 9, Muted);
        host.BackColor = Canvas;
        host.Anchor = AnchorStyles.Left;
        bar.Controls.Add(host, 0, 0);
        ConfigureButton(cancelLogin, L.Text(Message.Cancel), false);
        bar.Controls.Add(cancelLogin, 1, 0);
        table.Controls.Add(bar, 0, 0);
        browserHost.Dock = DockStyle.Fill;
        browserHost.BackColor = Color.White;
        browserHost.Margin = Padding.Empty;
        table.Controls.Add(browserHost, 0, 1);
        browser.Controls.Add(table);
    }

    private static TableLayoutPanel CardTable(Panel parent, int rows)
    {
        parent.AutoScroll = true;
        var table = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = rows, Padding = Padding.Empty, Margin = Padding.Empty, BackColor = Canvas };
        table.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (int i = 0; i < rows; i++) table.RowStyles.Add(new(SizeType.AutoSize));
        parent.Controls.Add(table);
        table.SizeChanged += (_, _) => CenterCard(parent, table);
        return table;
    }

    private static void CenterCard(Panel panel, TableLayoutPanel table)
    {
        if (table == null || panel.ClientSize.Width <= 0) return;
        int width = Math.Min(panel.ClientSize.Width, 360 * panel.DeviceDpi / 96);
        table.MinimumSize = new(width, 0);
        table.MaximumSize = new(width, 0);
        table.Left = Math.Max(0, (panel.ClientSize.Width - width) / 2);
        table.Top = Math.Max(0, (panel.ClientSize.Height - table.Height) / 2);
    }

    private void StyleLabel(Label label, string text, float size, Color color, FontStyle style = FontStyle.Regular)
    {
        label.Text = text;
        label.Font = UiFont(size, style);
        label.ForeColor = color;
        label.BackColor = Canvas;
        label.AutoSize = true;
        label.Dock = DockStyle.Fill;
        label.Margin = new(0, 0, 0, 12);
        label.UseMnemonic = false;
    }

    private void ConfigureButton(Button button, string text, bool primary)
    {
        button.Text = text;
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.Padding = new(16, 4, 16, 4);
        button.MinimumSize = new(0, primary ? 40 : 32);
        button.Font = UiFont(10);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.BackColor = primary ? Accent : Canvas;
        button.ForeColor = primary ? Color.White : Muted;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(0, 108, 179) : Surface;
        button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(0, 92, 153) : Border;
        button.Cursor = Cursors.Hand;
        button.Margin = Padding.Empty;
        button.UseVisualStyleBackColor = false;
    }

    private void UpdateRememberHint() => tips.SetToolTip(remember, L.Text(remember.Checked ? Message.RememberTip : Message.PrivateTip));

    private void ChangeLanguage()
    {
        if (applyingLanguage || languageSelector.SelectedIndex < 0) return;
        string[] modes = ["ru", "en"];
        L.SetMode(modes[languageSelector.SelectedIndex]);
        settings = settings with { Language = L.Mode };
        if (!testing && !settings.Save()) SetNotice(new(Message.SettingsFailed));
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        applyingLanguage = true;
        try
        {
            signInTitle.Text = L.Text(Message.SignInTitle);
            remember.Text = L.Text(Message.Remember);
            remember.AccessibleName = remember.Text;
            signIn.Text = L.Text(Message.SignIn);
            forget.Text = L.Text(Message.Forget);
            logButton.Text = L.Text(Message.Log);
            cancelLogin.Text = L.Text(Message.Cancel);
            languageSelector.AccessibleName = L.Text(Message.Language);
            languageSelector.Items.Clear();
            languageSelector.Items.AddRange(["Русский", "English"]);
            languageSelector.SelectedIndex = L.Russian ? 0 : 1;
            tips.SetToolTip(forget, L.Text(Message.ForgetTip));
            tips.SetToolTip(logButton, L.Text(Message.LogTip));
            tips.SetToolTip(languageSelector, L.Text(Message.LanguageTip));
            UpdateRememberHint();
            UpdateActivityText();
            homeHint.Text = homeNotice?.Text ?? "";
        }
        finally { applyingLanguage = false; }
    }

    private void SetNotice(UiText notice)
    {
        homeNotice = notice;
        homeHint.Text = notice.Text;
    }

    private void ShowPanel(Panel panel)
    {
        home.Visible = panel == home;
        browser.Visible = panel == browser;
        activity.Visible = panel == activity;
        panel.BringToFront();
        languageSelector.Enabled = phase is LoginPhase.Home or LoginPhase.Failed or LoginPhase.Finished;
        AdaptLayout();
        AcceptButton = panel == home ? signIn : primaryAction.Visible && panel == activity ? primaryAction : null;
        CancelButton = panel == browser ? cancelLogin : panel == activity && secondaryAction.Visible ? secondaryAction : null;
    }

    private void AdaptLayout()
    {
        if (homeTable == null || activityTable == null) return;
        bool compact = ClientSize.Height * 96 / DeviceDpi < 400 || ClientSize.Width * 96 / DeviceDpi < 440;
        int padding = (compact ? 16 : 24) * DeviceDpi / 96;
        shell.Padding = new(padding, 12 * DeviceDpi / 96, padding, 12 * DeviceDpi / 96);
        CenterCard(home, homeTable);
        CenterCard(activity, activityTable);
    }

    private void ShowActivity(LoginPhase next, Message title, UiText? detail = null)
    {
        phase = next;
        activityHeading = title;
        activityBody = detail;
        UpdateActivityText();
        progress.Visible = next is LoginPhase.Preparing or LoginPhase.Exchanging;
        primaryAction.Visible = next is LoginPhase.Failed or LoginPhase.Running or LoginPhase.Finished;
        secondaryAction.Visible = next != LoginPhase.Running;
        ShowPanel(activity);
    }

    private void UpdateActivityText()
    {
        activityTitle.Text = L.Text(activityHeading);
        activityTitle.ForeColor = Ink;
        activityDetail.Text = activityBody?.Text ?? "";
        activityDetail.Visible = activityDetail.Text.Length > 0;
        primaryAction.Text = L.Text(phase == LoginPhase.Running ? Message.Minimize : phase == LoginPhase.Finished ? Message.LaunchAgain : Message.Retry);
        secondaryAction.Text = L.Text(phase is LoginPhase.Preparing or LoginPhase.Exchanging ? Message.Cancel : Message.Back);
    }
}
