using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace NavyNight
{
    /// <summary>
    /// Reports which app is in front. Event driven: it uses no CPU while nothing changes.
    /// Taskbar, Start and Alt+Tab do not count as apps, so passing through them causes no flicker.
    /// </summary>
    internal sealed class ForegroundWatcher : IDisposable
    {
        private const int SettleMilliseconds = 120;

        private static readonly HashSet<string> ShellClasses = new HashSet<string>
        {
            "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow",
            "MultitaskingViewFrame", "TaskSwitcherWnd", "ForegroundStaging", "#32768"
        };

        private static readonly HashSet<string> ShellProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "StartMenuExperienceHost.exe", "SearchHost.exe", "ShellExperienceHost.exe",
            "ShellHost.exe", "TextInputHost.exe", "LockApp.exe"
        };

        private readonly Native.WinEventProc callback; // field keeps the delegate alive
        private readonly IntPtr foregroundHook;
        private readonly IntPtr minimizeHook;
        private readonly Timer settle = new Timer();
        private readonly uint ownPid;
        private IntPtr lastWindow;

        /// <summary>Handle of our settings window, the only one of ours that counts as an app.</summary>
        public Func<IntPtr> OwnWindow;
        public event Action Changed;

        /// <summary>Exe name such as "chrome.exe"; null for our own window or an unknown app.</summary>
        public string CurrentExe { get; private set; }
        public bool OwnWindowInFront { get; private set; }

        public ForegroundWatcher()
        {
            using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess()) ownPid = (uint)me.Id;
            callback = delegate { settle.Stop(); settle.Start(); };
            foregroundHook = Hook(Native.EVENT_SYSTEM_FOREGROUND);
            minimizeHook = Hook(Native.EVENT_SYSTEM_MINIMIZESTART);
            settle.Interval = SettleMilliseconds;
            settle.Tick += delegate { settle.Stop(); Refresh(); };
        }

        private IntPtr Hook(uint ev)
        {
            return Native.SetWinEventHook(ev, ev, IntPtr.Zero, callback, 0, 0, Native.WINEVENT_OUTOFCONTEXT);
        }

        public void Refresh()
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);

            if (pid == ownPid)
            {
                // Our tray menu and message boxes are ignored; only the settings window counts.
                if (OwnWindow != null && hwnd == OwnWindow()) Set(hwnd, null, true);
                return;
            }

            string className = Native.ClassName(hwnd);
            string exe = hwnd == IntPtr.Zero ? null : ExeOf(hwnd, pid, className);
            if (hwnd == IntPtr.Zero || ShellClasses.Contains(className) || (exe != null && ShellProcesses.Contains(exe)))
            {
                // Keep the current mode unless the app we were following is gone.
                bool gone = Native.IsIconic(lastWindow) || !Native.IsWindowVisible(lastWindow);
                if (gone) Set(IntPtr.Zero, null, false);
                return;
            }
            Set(hwnd, exe, false);
        }

        private void Set(IntPtr hwnd, string exe, bool own)
        {
            lastWindow = hwnd;
            if (exe == CurrentExe && own == OwnWindowInFront) return;
            CurrentExe = exe;
            OwnWindowInFront = own;
            if (Changed != null) Changed();
        }

        /// <summary>Store apps sit inside ApplicationFrameHost, so look for the real process within.</summary>
        internal static string ExeOf(IntPtr hwnd, uint pid, string className)
        {
            if (className == "ApplicationFrameWindow")
            {
                uint framePid = pid;
                Native.EnumChildWindows(hwnd, delegate(IntPtr child, IntPtr unused)
                {
                    uint childPid;
                    Native.GetWindowThreadProcessId(child, out childPid);
                    if (childPid == framePid) return true;
                    pid = childPid;
                    return false;
                }, IntPtr.Zero);
            }
            return Native.ProcessExe(pid);
        }

        public void Dispose()
        {
            settle.Dispose();
            Native.UnhookWinEvent(foregroundHook);
            Native.UnhookWinEvent(minimizeHook);
        }
    }
}
