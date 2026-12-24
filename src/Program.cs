using System;
using System.Threading;
using System.Windows.Forms;

namespace NavyNight
{
    internal static class Program
    {
        /// <summary>
        /// Options: --startup (stay in the tray, no window), --data FOLDER (keep settings there).
        /// </summary>
        [STAThread]
        private static void Main(string[] args)
        {
            bool startup = Array.IndexOf(args, "--startup") >= 0;
            int data = Array.IndexOf(args, "--data");
            string folder = data >= 0 && data + 1 < args.Length ? args[data + 1] : null;

            bool first;
            using (Mutex mutex = new Mutex(true, "NavyNight.Running", out first))
            using (EventWaitHandle showWindow = new EventWaitHandle(false, EventResetMode.AutoReset, "NavyNight.Show"))
            {
                if (!first)
                {
                    showWindow.Set(); // the running copy opens its window
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

                using (TrayApp app = new TrayApp(new SettingsStore(folder)))
                {
                    if (!app.EffectReady)
                    {
                        MessageBox.Show("Windows did not allow Navy Night to change screen colours on this PC.",
                            "Navy Night", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                    {
                        app.RestoreColours();
                        MessageBox.Show("Navy Night hit a problem and will close. Your screen colours are back to normal.\n\n"
                            + e.Exception.Message, "Navy Night", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        Environment.Exit(1);
                    };

                    SynchronizationContext ui = SynchronizationContext.Current;
                    ThreadPool.RegisterWaitForSingleObject(showWindow, delegate
                    {
                        ui.Post(delegate { app.ShowSettings(); }, null);
                    }, null, Timeout.Infinite, false);

                    if (!startup) app.ShowSettings();
                    Application.Run(app);
                }
            }
        }
    }
}
