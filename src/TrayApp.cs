using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace NavyNight
{
    /// <summary>Connects settings, the app in front, the clock and the screen effect.</summary>
    internal sealed class TrayApp : ApplicationContext
    {
        private const int AppSwitchFade = 250;
        private const int ToggleFade = 180;
        private const int ClockFade = 3000;
        private const int ClockInterval = 30000;

        private readonly SettingsStore store;
        private readonly ScreenEffect effect = new ScreenEffect();
        private readonly ForegroundWatcher watcher = new ForegroundWatcher();
        private readonly ToggleHotkey hotkey = new ToggleHotkey();
        private readonly EmergencyGuard emergency;
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly Timer clock = new Timer();
        private readonly Timer saveSoon = new Timer();
        private readonly Icon iconOn = TrayIcons.Create(true);
        private readonly Icon iconOff = TrayIcons.Create(false);
        private readonly HashSet<string> announced = new HashSet<string>();
        private SettingsForm form;

        public Settings Settings { get; private set; }
        public List<string> Warnings { get; private set; }
        public Keys EmergencyKeys { get { return emergency.Active; } }
        public bool EffectReady { get { return effect.Ready; } }

        /// <summary>Raised whenever the look, the mode or the warnings change.</summary>
        public event Action Updated;

        public TrayApp(SettingsStore store)
        {
            this.store = store;
            Settings = store.Load();
            Warnings = new List<string>();
            emergency = new EmergencyGuard(SynchronizationContext.Current, EmergencyReset);
            if (!effect.Ready) return;

            hotkey.Pressed += Toggle;
            watcher.OwnWindow = delegate { return form == null ? IntPtr.Zero : form.Handle; };
            watcher.Changed += delegate { Refresh(AppSwitchFade); };
            watcher.Refresh();
            Refresh(ToggleFade); // first of all, so the screen is comfortable right away

            BuildTray();
            StartupOption.RefreshPath();
            clock.Tick += delegate { OnClock(); };
            ScheduleClock();
            clock.Start();
            saveSoon.Interval = 500;
            saveSoon.Tick += delegate { SaveNow(); };

            SystemEvents.PowerModeChanged += OnPower;
            SystemEvents.SessionSwitch += OnSession;
            SystemEvents.DisplaySettingsChanged += OnDisplay;
            SystemEvents.TimeChanged += OnDisplay;

            CheckConflicts();

            if (!hotkey.Set(Settings.ToggleHotkey))
                Notify(Hotkey.Text(Settings.ToggleHotkey) + " is used by another program. Pick another shortcut in Settings.");
            if (EmergencyKeys == Keys.None)
                Notify("The emergency shortcut is used by another program. To reset colours, exit Navy Night from the tray.");
        }

        // ---- State ----

        public Look CurrentLook { get { return Settings.LookAt(DateTime.Now); } }

        public AppMode CurrentMode
        {
            get
            {
                if (!Settings.Enabled) return AppMode.Off;
                return watcher.OwnWindowInFront ? AppMode.Navy : Settings.ModeFor(watcher.CurrentExe);
            }
        }

        /// <summary>Call after any setting changed: shows it now and saves it shortly after.</summary>
        public void SettingsChanged(int fade)
        {
            saveSoon.Stop();
            saveSoon.Start();
            Refresh(fade);
        }

        public void Toggle()
        {
            Settings.Enabled = !Settings.Enabled;
            SettingsChanged(ToggleFade);
        }

        public bool SetHotkey(Keys keys)
        {
            if (!hotkey.Set(keys)) return false;
            Settings.ToggleHotkey = keys;
            SettingsChanged(0);
            return true;
        }

        private void Refresh(int fade)
        {
            effect.FadeTo(ColorMath.Build(CurrentMode, CurrentLook), fade);
            tray.Icon = Settings.Enabled ? iconOn : iconOff;
            tray.Text = Settings.Enabled ? "Navy Night is on" : "Navy Night is off";
            if (Updated != null) Updated();
        }

        /// <summary>Ticks every 30 seconds, lined up with the minute so evening mode is on time.</summary>
        private void ScheduleClock()
        {
            DateTime now = DateTime.Now;
            int sinceTick = (now.Second * 1000 + now.Millisecond) % ClockInterval;
            clock.Interval = ClockInterval - sinceTick + 20;
        }

        private void OnClock()
        {
            ScheduleClock();
            watcher.Refresh();
            Refresh(ClockFade); // evening mode starts or ends here
            CheckConflicts();
        }

        private void EmergencyReset()
        {
            Settings.Enabled = false;
            effect.FadeTo(ColorMath.Identity(), 0);
            effect.Reapply();
            SettingsChanged(0);
        }

        public void RestoreColours()
        {
            effect.Dispose();
        }

        // ---- Conflicts and system events ----

        private void CheckConflicts()
        {
            List<string> found = Conflicts.Find();
            if (effect.WasOverwritten())
            {
                // Windows lets the first program that set a matrix keep it until it closes.
                effect.Reapply();
                if (effect.WasOverwritten()) found.Add(Conflicts.Blocked);
            }

            if (Settings.Enabled)
                foreach (string warning in found)
                    if (announced.Add(warning)) Notify(warning);
            announced.RemoveWhere(delegate(string w) { return !found.Contains(w); });

            Warnings = found;
            if (Updated != null) Updated();
        }

        private void OnPower(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) Restore();
        }

        private void OnSession(object sender, SessionSwitchEventArgs e)
        {
            Restore();
        }

        private void OnDisplay(object sender, EventArgs e)
        {
            Restore();
        }

        private void Restore()
        {
            Refresh(0);
            effect.Reapply();
        }

        // ---- Tray ----

        private void BuildTray()
        {
            tray.MouseDown += delegate(object s, MouseEventArgs e)
            {
                // Built on first use: creating a menu loads every installed font, which can take a second.
                if (e.Button == MouseButtons.Right && tray.ContextMenuStrip == null) tray.ContextMenuStrip = BuildMenu();
            };
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) Toggle();
            };
            tray.Icon = iconOn;
            tray.Visible = true;
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new NavyMenuRenderer();
            menu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                FillMenu(menu);
                e.Cancel = false; // WinForms cancels menus that were empty before this event
            };
            return menu;
        }

        private void FillMenu(ContextMenuStrip menu)
        {
            menu.Items.Clear();
            Add(menu.Items, Settings.Enabled ? "Turn off" : "Turn on", false, Toggle)
                .ShortcutKeyDisplayString = Hotkey.Text(Settings.ToggleHotkey);
            menu.Items.Add(new ToolStripSeparator());

            for (int i = 0; i < Preset.All.Length; i++)
            {
                int index = i;
                Add(menu.Items, Preset.All[i].Name, Settings.PresetIndex == i, delegate
                {
                    Settings.PresetIndex = index;
                    SettingsChanged(ToggleFade);
                });
            }
            menu.Items.Add(new ToolStripSeparator());

            string exe = watcher.CurrentExe;
            if (exe != null)
            {
                ToolStripMenuItem app = new ToolStripMenuItem("For " + exe);
                foreach (AppMode mode in Enum.GetValues(typeof(AppMode)))
                {
                    AppMode choice = mode;
                    Add(app.DropDownItems, ModeText.Name(mode), Settings.ModeFor(exe) == mode, delegate
                    {
                        Settings.SetRule(exe, choice);
                        SettingsChanged(AppSwitchFade);
                    });
                }
                menu.Items.Add(app);
            }
            Add(menu.Items, "Settings", false, ShowSettings);
            Add(menu.Items, "Exit", false, ExitThread);
        }

        private static ToolStripMenuItem Add(ToolStripItemCollection items, string text, bool isChecked, Action click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Checked = isChecked;
            item.Click += delegate { click(); };
            items.Add(item);
            return item;
        }

        private void Notify(string text)
        {
            tray.ShowBalloonTip(8000, "Navy Night", text, ToolTipIcon.None);
        }

        public void ShowSettings()
        {
            if (form == null)
            {
                form = new SettingsForm(this);
                form.FormClosed += delegate { form = null; };
            }
            CheckConflicts();
            form.Show();
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
        }

        // ---- Closing ----

        private void SaveNow()
        {
            saveSoon.Stop();
            string error = store.Save(Settings);
            if (error != null) Notify("Settings could not be saved: " + error);
        }

        /// <summary>Removes the startup entry and settings, restores colours and closes.</summary>
        public void RemoveEverything()
        {
            saveSoon.Stop();
            effect.Dispose();
            string problem = null;
            try
            {
                StartupOption.Enabled = false;
                store.Delete();
            }
            catch (System.IO.IOException e) { problem = e.Message; }
            catch (UnauthorizedAccessException e) { problem = e.Message; }

            MessageBox.Show(problem == null
                ? "Startup entry and settings are gone, and your colours are back to normal.\n\nTo finish, delete NavyNight.exe."
                : "Colours are back to normal, but some settings could not be deleted:\n" + problem,
                "Navy Night", MessageBoxButtons.OK, MessageBoxIcon.Information);
            base.ExitThreadCore();
        }

        protected override void ExitThreadCore()
        {
            SaveNow();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.PowerModeChanged -= OnPower;
                SystemEvents.SessionSwitch -= OnSession;
                SystemEvents.DisplaySettingsChanged -= OnDisplay;
                SystemEvents.TimeChanged -= OnDisplay;
                tray.Visible = false;
                tray.Dispose();
                clock.Dispose();
                saveSoon.Dispose();
                watcher.Dispose();
                hotkey.Dispose();
                effect.Dispose();
                iconOn.Dispose();
                iconOff.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
