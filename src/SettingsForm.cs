using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace NavyNight
{
    internal sealed class SettingsForm : Form
    {
        private const int ContentWidth = 400, Margin16 = 16, PageTop = 152, PageHeight = 372;

        private readonly TrayApp app;
        private readonly Settings settings;
        private readonly float scale;
        private readonly FlatSwitch power;
        private readonly Label status;
        private readonly Label warning;
        private readonly List<FlatButton> tabs = new List<FlatButton>();
        private readonly List<Panel> pages = new List<Panel>();
        private readonly List<FlatButton> presets = new List<FlatButton>();
        private readonly Dictionary<AppMode, FlatButton> modes = new Dictionary<AppMode, FlatButton>();
        private ListBox apps;
        private Label modeHelp;
        private Label eveningNote;
        private Label hotkeyNote;

        public SettingsForm(TrayApp app)
        {
            this.app = app;
            settings = app.Settings;
            scale = DeviceDpi / 96f;

            Text = "Navy Night";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 9.75f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(ContentWidth + 2 * Margin16), S(PageTop + PageHeight + 68));

            power = new FlatSwitch();
            power.Text = "Navy Night";
            power.AccessibleName = "Navy Night on or off";
            power.Font = new Font("Segoe UI Semibold", 14f);
            Place(this, power, 0, 14, ContentWidth, 34);
            power.Switched += delegate { app.Toggle(); };

            status = AddLabel(this, "", 0, 50, 42, true);

            string[] names = { "Colours", "Apps", "Evening and shortcuts" };
            int[] widths = { 104, 92, 188 };
            int x = 0;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                FlatButton tab = new FlatButton(names[i]);
                tab.AccessibleRole = AccessibleRole.PageTab;
                Place(this, tab, x, 100, widths[i], 34);
                tab.Click += delegate { ShowPage(index); };
                tabs.Add(tab);
                x += widths[i] + 8;

                Panel page = new Panel();
                Place(this, page, 0, PageTop, ContentWidth, PageHeight);
                pages.Add(page);
            }

            warning = AddLabel(this, "", 0, PageTop + PageHeight + 8, 54, false);

            BuildColours(pages[0]);
            BuildApps(pages[1]);
            BuildEvening(pages[2]);
            ShowPage(0);

            app.Updated += RefreshView;
            RefreshView();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            app.Updated -= RefreshView;
            base.OnFormClosed(e);
        }

        // ---- Pages ----

        private void BuildColours(Panel page)
        {
            for (int i = 0; i < Preset.All.Length; i++)
            {
                int index = i;
                FlatButton button = new FlatButton(Preset.All[i].Name);
                button.Font = new Font("Segoe UI", 8.25f);
                Place(page, button, i * 101, 0, 97, 60);
                button.Click += delegate { settings.PresetIndex = index; app.SettingsChanged(150); };
                presets.Add(button);
            }

            AddSlider(page, "Effect strength", 76, 0, 100, settings.Strength, delegate(int v) { settings.Strength = v; });
            AddSlider(page, "Text brightness", 134, Settings.MinText, Settings.MaxText, settings.TextBrightness,
                delegate(int v) { settings.TextBrightness = v; });
            AddSlider(page, "Screen dim", 192, 0, Settings.MaxDim, settings.Dim, delegate(int v) { settings.Dim = v; });
            AddSlider(page, "Warmth", 250, 0, 100, settings.Warmth, delegate(int v) { settings.Warmth = v; });
            eveningNote = AddLabel(page, "", 0, 312, 44, true);
        }

        private void BuildApps(Panel page)
        {
            AddLabel(page, "Choose what happens while an app is in front. The effect covers the whole screen, "
                + "so other visible windows change with it.", 0, 0, 44, true);

            apps = new ListBox();
            apps.BorderStyle = BorderStyle.None;
            apps.DrawMode = DrawMode.OwnerDrawFixed;
            apps.ItemHeight = S(28);
            apps.IntegralHeight = false;
            apps.AccessibleName = "Apps with their own setting";
            Place(page, apps, 0, 50, ContentWidth, 172);
            apps.DrawItem += DrawApp;
            apps.SelectedIndexChanged += delegate { RefreshModes(); };
            apps.HandleCreated += delegate { Native.SetWindowTheme(apps.Handle, "DarkMode_Explorer", null); };

            int x = 0;
            foreach (AppMode mode in new[] { AppMode.Navy, AppMode.DimWarm, AppMode.Invert, AppMode.Off })
            {
                AppMode choice = mode;
                FlatButton button = new FlatButton(ModeText.Name(mode));
                Place(page, button, x, 232, 97, 34);
                button.Click += delegate { ChangeMode(choice); };
                modes[mode] = button;
                x += 101;
            }
            modeHelp = AddLabel(page, "", 0, 272, 40, true);

            FlatButton open = new FlatButton("Add open app");
            Place(page, open, 0, 324, 130, 36);
            open.Click += delegate { ShowOpenApps(open); };
            FlatButton browse = new FlatButton("Add from file");
            Place(page, browse, 138, 324, 130, 36);
            browse.Click += delegate { BrowseForApp(); };
            FlatButton remove = new FlatButton("Remove");
            Place(page, remove, 276, 324, 124, 36);
            remove.Click += delegate
            {
                AppRule rule = apps.SelectedItem as AppRule;
                if (rule == null) return;
                settings.Rules.Remove(rule);
                FillApps(null);
                app.SettingsChanged(150);
            };
            FillApps(null);
        }

        private void BuildEvening(Panel page)
        {
            AddSwitch(page, "Dim and warm automatically", 0, settings.EveningEnabled,
                delegate(bool on) { settings.EveningEnabled = on; app.SettingsChanged(300); });
            AddLabel(page, "From", 0, 38, 28, false).Width = S(44);
            AddTime(page, "Evening starts at", 46, settings.EveningStart, delegate(int m) { settings.EveningStart = m; });
            AddLabel(page, "to", 122, 38, 28, false).Width = S(24);
            AddTime(page, "Evening ends at", 148, settings.EveningEnd, delegate(int m) { settings.EveningEnd = m; });
            AddLabel(page, "24-hour time, like 18:00", 224, 38, 28, true).Width = S(176);

            AddSlider(page, "Evening dim", 72, 0, Settings.MaxDim, settings.EveningDim, delegate(int v) { settings.EveningDim = v; });
            AddSlider(page, "Evening warmth", 126, 0, 100, settings.EveningWarmth, delegate(int v) { settings.EveningWarmth = v; });

            AddLabel(page, "On/off shortcut", 0, 188, 28, false).Width = S(180);
            FlatButton key = new FlatButton(Hotkey.Text(settings.ToggleHotkey));
            key.AccessibleName = "Change the on/off shortcut";
            Place(page, key, 190, 186, 210, 32);
            key.Click += delegate { CaptureHotkey(key); };
            hotkeyNote = AddLabel(page, "", 0, 222, 42, true);
            hotkeyNote.Text = EmergencyText();

            AddSwitch(page, "Start with Windows", 272, StartupOption.Enabled, delegate(bool on) { StartupOption.Enabled = on; });

            FlatButton remove = new FlatButton("Remove from this PC");
            Place(page, remove, 0, 324, 190, 36);
            remove.Click += delegate
            {
                if (MessageBox.Show(this, "Delete the startup entry and all Navy Night settings, and close the app?",
                    "Navy Night", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
                    app.RemoveEverything();
            };
            FlatButton exit = new FlatButton("Exit Navy Night");
            Place(page, exit, 210, 324, 190, 36);
            exit.Click += delegate { app.ExitThread(); };
        }

        private string EmergencyText()
        {
            return app.EmergencyKeys == Keys.None
                ? "The emergency shortcut is not available: another program uses it."
                : "Emergency: " + Hotkey.Text(app.EmergencyKeys) + " brings normal colours back at once.";
        }

        // ---- Apps page ----

        private void FillApps(string select)
        {
            apps.Items.Clear();
            foreach (AppRule rule in settings.Rules) apps.Items.Add(rule);
            int index = select == null ? 0 : settings.Rules.IndexOf(settings.FindRule(select));
            if (apps.Items.Count > 0) apps.SelectedIndex = Math.Max(0, index);
            RefreshModes();
        }

        private void DrawApp(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            AppRule rule = (AppRule)apps.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush b = new SolidBrush(selected ? Theme.Line : Theme.Card)) e.Graphics.FillRectangle(b, e.Bounds);
            Rectangle r = Rectangle.Inflate(e.Bounds, -S(10), 0);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(e.Graphics, rule.Exe, Font, new Rectangle(r.X, r.Y, r.Width - S(100), r.Height), Theme.Text, flags);
            TextRenderer.DrawText(e.Graphics, ModeText.Name(rule.Mode), Font, r, selected ? Theme.Text : Theme.Muted, flags | TextFormatFlags.Right);
        }

        private void RefreshModes()
        {
            AppRule rule = apps.SelectedItem as AppRule;
            foreach (KeyValuePair<AppMode, FlatButton> pair in modes)
            {
                pair.Value.Enabled = rule != null;
                pair.Value.Selected = rule != null && rule.Mode == pair.Key;
            }
            modeHelp.Text = rule == null ? "Add an app to give it its own setting." : ModeText.Help(rule.Mode);
        }

        private void ChangeMode(AppMode mode)
        {
            AppRule rule = apps.SelectedItem as AppRule;
            if (rule == null) return;
            rule.Mode = mode;
            RefreshModes();
            apps.Invalidate();
            app.SettingsChanged(150);
        }

        private void AddApp(string exe)
        {
            if (settings.FindRule(exe) == null) settings.SetRule(exe, AppMode.Off);
            FillApps(exe);
            app.SettingsChanged(150);
        }

        private void ShowOpenApps(Control anchor)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new NavyMenuRenderer();
            foreach (string exe in OpenApps())
            {
                string name = exe;
                if (settings.FindRule(exe) == null) menu.Items.Add(exe, null, delegate { AddApp(name); });
            }
            if (menu.Items.Count == 0) menu.Items.Add("No other apps are open").Enabled = false;
            menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(anchor, 0, anchor.Height);
        }

        private static SortedSet<string> OpenApps()
        {
            SortedSet<string> names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Process p in Process.GetProcesses())
                using (p)
                {
                    IntPtr window = p.MainWindowHandle;
                    if (window == IntPtr.Zero) continue;
                    string exe = ForegroundWatcher.ExeOf(window, (uint)p.Id, Native.ClassName(window));
                    if (exe != null && exe != "ApplicationFrameHost.exe" && exe != "TextInputHost.exe"
                        && p.Id != Process.GetCurrentProcess().Id) names.Add(exe);
                }
            return names;
        }

        private void BrowseForApp()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose an app";
                dialog.Filter = "Apps (*.exe)|*.exe";
                if (dialog.ShowDialog(this) == DialogResult.OK) AddApp(Path.GetFileName(dialog.FileName));
            }
        }

        // ---- Shortcut capture ----

        private FlatButton capturing;

        private void CaptureHotkey(FlatButton button)
        {
            capturing = button;
            button.Text = "Press keys, or Esc";
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            if (capturing == null) return base.ProcessCmdKey(ref msg, keys);

            Keys key = keys & Keys.KeyCode;
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu) return true;
            if (key != Keys.Escape)
            {
                string problem = Hotkey.Problem(keys);
                if (problem == null && !app.SetHotkey(keys)) problem = "Another program already uses " + Hotkey.Text(keys) + ".";
                hotkeyNote.Text = problem ?? EmergencyText();
                if (problem != null) return true; // let the user try again
            }
            capturing.Text = Hotkey.Text(settings.ToggleHotkey);
            capturing = null;
            return true;
        }

        // ---- View ----

        private void ShowPage(int index)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].Visible = i == index;
                tabs[i].Selected = i == index;
            }
        }

        private void RefreshView()
        {
            Look look = app.CurrentLook;
            AppMode mode = app.CurrentMode;
            Theme.Use(mode, look);
            Theme.ApplyToWindow(this);
            Paint(this);

            power.On = settings.Enabled;
            status.Text = !settings.Enabled
                ? "Off. Your screen shows its normal colours."
                : "On. " + Hotkey.Text(settings.ToggleHotkey) + " turns it on or off.";
            eveningNote.Text = settings.IsEvening(DateTime.Now)
                ? "Evening mode is active: at least " + settings.EveningDim + "% dim and " + settings.EveningWarmth + "% warmth."
                : "";
            warning.Text = app.Warnings.Count == 0 ? "" : app.Warnings[0];
            for (int i = 0; i < presets.Count; i++)
            {
                presets[i].Selected = settings.PresetIndex == i;
                // The effect cannot show anything darker than the current background, so the samples
                // are drawn at twice the brightness to keep their tints easy to tell apart.
                Color c = Preset.All[i].Background;
                presets[i].Swatch = ColorMath.PreImage(mode, look, Color.FromArgb(c.R * 2, c.G * 2, c.B * 2));
            }
            Invalidate(true);
        }

        private new static void Paint(Control root)
        {
            foreach (Control c in root.Controls) Paint(c);
            root.BackColor = root is ListBox || root is TextBox ? Theme.Card : Theme.Back;
            root.ForeColor = "muted".Equals(root.Tag) ? Theme.Muted : Theme.Text;
        }

        // ---- Layout helpers (sizes are in 96-dpi units) ----

        private int S(int value)
        {
            return (int)Math.Round(value * scale);
        }

        private void Place(Control parent, Control child, int x, int y, int width, int height)
        {
            int left = parent == this ? Margin16 : 0;
            child.Bounds = new Rectangle(S(x + left), S(y), S(width), S(height));
            parent.Controls.Add(child);
        }

        private Label AddLabel(Control parent, string text, int x, int y, int height, bool muted)
        {
            Label label = new Label();
            label.Text = text;
            label.UseMnemonic = false;
            label.Tag = muted ? "muted" : null;
            Place(parent, label, x, y, ContentWidth - x, height);
            label.Left -= S(3); // labels pad their text; line it up with everything else
            return label;
        }

        private void AddSlider(Control page, string text, int y, int min, int max, int value, Action<int> set)
        {
            FlatSlider slider = new FlatSlider(text, min, max, value);
            Place(page, slider, 0, y, ContentWidth, 48);
            slider.Moved += delegate(int v) { set(v); app.SettingsChanged(0); };
        }

        private void AddSwitch(Control page, string text, int y, bool on, Action<bool> set)
        {
            FlatSwitch toggle = new FlatSwitch();
            toggle.Text = text;
            toggle.On = on;
            Place(page, toggle, 0, y, ContentWidth, 32);
            toggle.Switched += set;
        }

        private void AddTime(Control page, string name, int x, int minutes, Action<int> set)
        {
            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.FixedSingle;
            box.TextAlign = HorizontalAlignment.Center;
            box.AccessibleName = name;
            box.Text = TimeText(minutes);
            Place(page, box, x, 36, 66, 26);
            Action commit = delegate
            {
                DateTime time;
                if (DateTime.TryParseExact(box.Text.Trim(), "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time)
                    || DateTime.TryParseExact(box.Text.Trim() + ":00", "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
                {
                    int next = time.Hour * 60 + time.Minute;
                    if (next != minutes)
                    {
                        minutes = next;
                        set(next);
                        app.SettingsChanged(300);
                    }
                }
                box.Text = TimeText(minutes); // a mistyped time goes back to the last good one
            };
            box.Leave += delegate { commit(); };
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                commit();
            };
        }

        private static string TimeText(int minutes)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", minutes / 60, minutes % 60);
        }
    }
}
