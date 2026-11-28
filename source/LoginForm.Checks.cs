using System.Drawing.Imaging;
using System.Text.Json;

namespace XboxAuthLauncher;

internal sealed partial class LoginForm
{
    // Explicit, local-only UI check: never starts authentication or a game, never writes user settings.
    private void RunLayoutChecks()
    {
        int index = Array.IndexOf(args, "--ui-check");
        string directory = Path.GetFullPath(index + 1 < args.Length ? args[index + 1] : "work/ui-check");
        Directory.CreateDirectory(directory);
        var results = new List<object>();
        try
        {
            foreach (var mode in new[] { "ru", "en" })
            foreach (var size in new[] { new Size(480, 440), new Size(775, 550) })
            {
                L.SetMode(mode);
                ApplyLocalization();
                ClientSize = size;
                ReturnHome();
                PerformLayout();
                CheckVisibleControl(signIn);
                CheckVisibleControl(forget);
                CheckVisibleControl(languageSelector);
                CheckVisibleControl(logButton);
                CheckNoOverlap(homeTable);
                Capture("home");
                ShowActivity(LoginPhase.Failed, Message.ErrorTitle, new(Message.PageLoadFailed, "ServerUnreachable"));
                PerformLayout();
                CheckVisibleControl(primaryAction);
                CheckVisibleControl(secondaryAction);
                CheckNoOverlap(activityTable);
                Capture("error");
                ShowActivity(LoginPhase.Exchanging, Message.XboxTitle, new(Message.GameToken));
                Capture("exchange");
                ShowPanel(browser);
                var placeholder = new Label { Text = "Microsoft", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Black };
                browserHost.Controls.Add(placeholder);
                PerformLayout();
                if (browserHost.Width < 320 || browserHost.Height < 180) throw new InvalidOperationException("Browser viewport too small.");
                CheckVisibleControl(cancelLogin);
                Capture("browser");
                browserHost.Controls.Remove(placeholder);
                placeholder.Dispose();

                void Capture(string name)
                {
                    PerformLayout();
                    using var bitmap = new Bitmap(Width, Height);
                    DrawToBitmap(bitmap, new(Point.Empty, Size));
                    bitmap.Save(Path.Combine(directory, $"{mode}-{name}-{size.Width}x{size.Height}.png"), ImageFormat.Png);
                    results.Add(new { language = mode, view = name, clientWidth = ClientSize.Width, clientHeight = ClientSize.Height, dpi = DeviceDpi });
                }
            }
            // Cancel/error must allow another attempt without Application.Restart().
            ReturnHome();
            if (phase != LoginPhase.Home || web != null || attempt != null) throw new InvalidOperationException("Reset retained an active login.");
            languageSelector.SelectedIndex = 0;
            if (!L.Russian || signIn.Text != L.Text(Message.SignIn) || settings.Language != "ru") throw new InvalidOperationException("Russian selection failed.");
            languageSelector.SelectedIndex = 1;
            if (L.Russian || signIn.Text != "Sign in and launch" || settings.Language != "en") throw new InvalidOperationException("English selection failed.");
            ResultCode = 0;
            File.WriteAllText(Path.Combine(directory, "result.json"), JsonSerializer.Serialize(new { success = true, results }));
        }
        catch (Exception error)
        {
            ResultCode = 1;
            File.WriteAllText(Path.Combine(directory, "result.json"), JsonSerializer.Serialize(new { success = false, error = error.Message, results }));
        }
        Close();
    }

    private void CheckVisibleControl(Control control)
    {
        var bounds = RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
        if (!control.Visible || !ClientRectangle.Contains(bounds))
            throw new InvalidOperationException("Clipped control: " + control.Text);
        for (var parent = control.Parent; parent != null && parent != this; parent = parent.Parent)
            if (!parent.ClientRectangle.Contains(parent.RectangleToClient(control.RectangleToScreen(control.ClientRectangle))))
                throw new InvalidOperationException("Clipped by parent: " + control.Text);
    }

    private static void CheckNoOverlap(TableLayoutPanel table)
    {
        var visible = table.Controls.Cast<Control>().Where(control => control.Visible).ToArray();
        for (int i = 0; i < visible.Length; i++)
            for (int j = i + 1; j < visible.Length; j++)
                if (visible[i].Bounds.IntersectsWith(visible[j].Bounds))
                    throw new InvalidOperationException("Overlapping rows: " + visible[i].Text + " / " + visible[j].Text);
    }
}
