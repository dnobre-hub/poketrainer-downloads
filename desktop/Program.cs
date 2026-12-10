namespace G_Pokefarm;

static class Program
{
    internal static EventWaitHandle? Activation;
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main(string[] args)
    {
        // To customize application configuration such as set high DPI settings or default font,
        // see https://aka.ms/applicationconfiguration.
        ApplicationConfiguration.Initialize();
        TrainerTypography.Initialize();
        using var instance = new Mutex(true, @"Local\SUPER_POKEIDLE.Desktop", out bool firstInstance);
        if (!firstInstance)
        {
            try { using var signal = EventWaitHandle.OpenExisting(@"Local\POKETRAINER.Show"); signal.Set(); return; } catch (WaitHandleCannotBeOpenedException) { }
            MessageBox.Show("O POKETRAINER já está aberto. Feche a versão anterior antes de abrir outra.",
                "POKETRAINER", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            _ = Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException)
        {
            MessageBox.Show("O Microsoft Edge WebView2 Runtime não está instalado.\n\nExecute o instalador do POKETRAINER para instalar o componente e tente novamente.",
                "POKETRAINER", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        using var activation = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\POKETRAINER.Show");
        Activation = activation;
        bool startup = args.Contains("--startup", StringComparer.OrdinalIgnoreCase);
        var preferences=DesktopPreferences.Load();
        if (startup&&!preferences.StartWithWindows)return;
        if (!DesktopStartupPolicy.SkipWelcome(startup,preferences.StartWithWindows)) using (var launcher = new TrainerLauncherForm())
        {
            if (launcher.ShowDialog() != DialogResult.OK) return;
        }
        Application.Run(new G_Pokefarm.ShellForm(DesktopStartupPolicy.Minimize(startup,preferences.StartMinimized),startup));
    }    
}
