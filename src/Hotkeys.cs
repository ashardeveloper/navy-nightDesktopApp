using System;
using System.Threading;
using System.Windows.Forms;

namespace NavyNight
{
    public static class Hotkey
    {
        public const Keys DefaultToggle = Keys.Control | Keys.Alt | Keys.Shift | Keys.N;

        /// <summary>Explains why a shortcut cannot be used, or returns null when it is fine.</summary>
        public static string Problem(Keys keys)
        {
            Keys key = keys & Keys.KeyCode;
            Keys mods = keys & Keys.Modifiers;
            if (key == Keys.None || key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu)
                return "Press a letter, number or F-key together with Ctrl or Alt.";
            if ((mods & (Keys.Control | Keys.Alt)) == 0)
                return "Include Ctrl or Alt in the shortcut.";
            if (mods == (Keys.Alt | Keys.Shift) && (key == Keys.D || key == Keys.S))
                return "Alt+Shift+D and Alt+Shift+S belong to the Navy Night Chrome extension.";
            if (Array.IndexOf(EmergencyGuard.Choices, keys) >= 0)
                return "This shortcut is reserved for the emergency reset.";
            return null;
        }

        public static string Text(Keys keys)
        {
            string text = "";
            if ((keys & Keys.Control) != 0) text += "Ctrl+";
            if ((keys & Keys.Alt) != 0) text += "Alt+";
            if ((keys & Keys.Shift) != 0) text += "Shift+";
            Keys key = keys & Keys.KeyCode;
            string name = key.ToString();
            return text + (key >= Keys.D0 && key <= Keys.D9 ? name.Substring(1) : name);
        }

        internal static bool Register(IntPtr hwnd, int id, Keys keys)
        {
            uint mods = Native.MOD_NOREPEAT;
            if ((keys & Keys.Alt) != 0) mods |= 1;
            if ((keys & Keys.Control) != 0) mods |= 2;
            if ((keys & Keys.Shift) != 0) mods |= 4;
            return Native.RegisterHotKey(hwnd, id, mods, (uint)(keys & Keys.KeyCode));
        }
    }

    /// <summary>The on/off shortcut.</summary>
    internal sealed class ToggleHotkey : NativeWindow, IDisposable
    {
        private const int Id = 1;
        private Keys current;
        public event Action Pressed;

        public ToggleHotkey()
        {
            CreateHandle(new CreateParams());
        }

        /// <summary>Switches to a new shortcut; keeps the old one when the new one is taken.</summary>
        public bool Set(Keys keys)
        {
            Native.UnregisterHotKey(Handle, Id);
            if (Hotkey.Register(Handle, Id, keys))
            {
                current = keys;
                return true;
            }
            if (current != Keys.None) Hotkey.Register(Handle, Id, current);
            return false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && Pressed != null) Pressed();
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            Native.UnregisterHotKey(Handle, Id);
            DestroyHandle();
        }
    }

    /// <summary>
    /// Emergency shortcut on its own thread, so it works even when the app is frozen:
    /// if the UI does not answer, the process ends itself and Windows restores the colours.
    /// </summary>
    internal sealed class EmergencyGuard
    {
        private const int AnswerMilliseconds = 800;

        public static readonly Keys[] Choices =
        {
            Keys.Control | Keys.Alt | Keys.Shift | Keys.R,
            Keys.Control | Keys.Alt | Keys.Shift | Keys.F12
        };

        private readonly SynchronizationContext ui;
        private readonly Action restore;
        private readonly ManualResetEvent started = new ManualResetEvent(false);

        /// <summary>The shortcut that was free, or None when both were taken.</summary>
        public Keys Active { get; private set; }

        public EmergencyGuard(SynchronizationContext ui, Action restore)
        {
            this.ui = ui;
            this.restore = restore;
            Thread thread = new Thread(Listen);
            thread.IsBackground = true;
            thread.Name = "Emergency shortcut";
            thread.Start();
            started.WaitOne();
        }

        private void Listen()
        {
            foreach (Keys keys in Choices)
            {
                if (!Hotkey.Register(IntPtr.Zero, 1, keys)) continue;
                Active = keys;
                break;
            }
            started.Set();

            Native.MSG msg;
            while (Native.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
                if (msg.message == Native.WM_HOTKEY) RestoreOrQuit();
        }

        private void RestoreOrQuit()
        {
            ManualResetEvent done = new ManualResetEvent(false);
            ui.Post(delegate { restore(); done.Set(); }, null);
            if (!done.WaitOne(AnswerMilliseconds)) Native.TerminateProcess(Native.GetCurrentProcess(), 1);
        }
    }
}
