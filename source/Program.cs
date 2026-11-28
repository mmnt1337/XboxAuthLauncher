namespace XboxAuthLauncher;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--self-test")) return SmokeTests.Run();
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        L.SetMode(SessionSettings.Load().Language);
        bool testing = args.Any(x => x.StartsWith("--probe-", StringComparison.Ordinal))
            || args.Contains("--smoke-ui") || args.Contains("--ui-check") || args.Contains("--preview-ui");
        using var instance = new Mutex(true, @"Local\XboxAuthLauncher.UI", out bool first);
        if (!first && !testing)
        {
            MessageBox.Show(L.Text(Message.AlreadyOpen), L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }
        try
        {
            var config = GameConfig.Load(GameConfig.FindRoot(args, AppContext.BaseDirectory, Environment.CurrentDirectory));
            using var form = new LoginForm(config, args);
            Application.Run(form);
            return form.ResultCode;
        }
        catch (Exception error)
        {
            var detail = error is LoginFailure failure ? failure.Detail : new UiText(Message.PrepareFailed, error.GetType().Name);
            Diagnostic.Write(detail);
            MessageBox.Show(detail.Text, L.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

}
