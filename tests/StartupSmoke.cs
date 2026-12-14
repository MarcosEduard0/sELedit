using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using sELedit;
using sELedit.configs;

internal static class StartupSmoke
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Control.CheckForIllegalCrossThreadCalls = true;
            string settingsPath = Path.Combine(Application.StartupPath, "Settings.xml");
            if (args[0] == "malformed")
                File.WriteAllText(settingsPath, "<Settings><broken>");
            else if (args[0] == "existing")
                File.WriteAllText(settingsPath, "<Settings><ElementsDataPath>arquivo-ausente.data</ElementsDataPath></Settings>");
            string original = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;

            using (var main = new MainWindow())
            {
                main.Opacity = 0;
                main.ShowInTaskbar = false;
                main.Show();
                var timer = Stopwatch.StartNew();
                while (timer.ElapsedMilliseconds < 600)
                {
                    Application.DoEvents();
                    Thread.Sleep(10);
                }
                Check(main.Enabled && main.IsHandleCreated && !main.IsDisposed, "Main window is available");
                Check(MainWindow.XmlData != null && MainWindow.database != null, "Startup initializes settings and cache");
                Check(MainWindow.database.item_color != null && MainWindow.database._suite != null, "Missing auxiliary files leave usable empty collections");
                Check(original == (File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null), "Startup preserves existing settings");

                using (var config = new Configs())
                {
                    config.Opacity = 0;
                    config.ShowInTaskbar = false;
                    config.Show(main);
                    Application.DoEvents();
                    Check(config.Visible && config.Enabled, "Configuration opens without valid Settings.xml");
                    var paths = config.Controls.Find("Elements_path_textbox", true);
                    Check(paths.Length == 1, "Game path field is available");
                    paths[0].Text = "C:\\Jogo com acentos\\a\u00e7\u00e3o\\elements.data";
                    typeof(Configs).GetMethod("Accept_button_Click", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(config, new object[] { config, EventArgs.Empty });
                    Check(config.ATT, "Configuration saves successfully");
                }
                bool loaded;
                var saved = Settings.Load(settingsPath, out loaded);
                Check(loaded && saved.ElementsDataPath.Contains("a\u00e7\u00e3o"), "Saved UTF-8 XML reloads with accented paths");
                main.Close();
                Application.DoEvents();
            }
            Console.WriteLine("PASS: " + args[0]);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
