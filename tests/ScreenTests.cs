using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

/// <summary>
/// Runs the real NavyNight.exe with throw-away settings and reads real screen pixels.
/// Copies of this program under other names act as the apps in front. Do not touch the PC while it runs.
/// </summary>
internal static class ScreenTests
{
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string title);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenThread(uint access, bool inherit, uint id);
    [DllImport("kernel32.dll")] private static extern uint SuspendThread(IntPtr thread);

    private static readonly Color[] Swatches = { Color.Black, Color.White, Color.Red, Color.Lime, Color.Blue, Color.FromArgb(0x28, 0x2C, 0x34) };
    private const int Cell = 40, Left = 60, Top = 60;
    private static string root, data;
    private static int failed, passed;
    private static readonly List<Process> windows = new List<Process>();
    private static Process app;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "window")
        {
            ShowSwatches();
            return 0;
        }
        if (Process.GetProcessesByName("NavyNight").Length > 0)
        {
            Console.WriteLine("Close Navy Night first, then run the screen tests.");
            return 1;
        }
        root = Path.GetDirectoryName(Application.ExecutablePath);
        data = Path.Combine(root, "test-settings");
        string part = args.Length > 0 ? args[0] : "all"; // colours, safety, evening or all
        try { Run(part); }
        finally
        {
            Stop(app);
            foreach (Process p in windows) Stop(p);
            if (Directory.Exists(data)) Directory.Delete(data, true);
        }
        Console.WriteLine("Screen tests: " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    private static void ShowSwatches()
    {
        Form f = new Form();
        f.FormBorderStyle = FormBorderStyle.None;
        f.StartPosition = FormStartPosition.Manual;
        f.TopMost = true;
        f.Bounds = new Rectangle(Left, Top, Cell * Swatches.Length, Cell);
        f.Paint += delegate(object s, PaintEventArgs e)
        {
            for (int i = 0; i < Swatches.Length; i++)
                using (SolidBrush b = new SolidBrush(Swatches[i])) e.Graphics.FillRectangle(b, i * Cell, 0, Cell, Cell);
        };
        Application.Run(f);
    }

    private static void Run(string part)
    {
        Process plain = OpenWindow("plain-app");
        Front(plain);
        Check("before: normal colours", 0x000000, 0xFFFFFF);
        if (part == "all" || part == "colours") Colours(plain);
        if (part == "all" || part == "safety") Safety();
        if (part == "all" || part == "evening") Evening();
    }

    private static void Colours(Process plain)
    {
        Process navy = OpenWindow("navy-app"), light = OpenWindow("light-app"), video = OpenWindow("video-app");
        Front(plain);

        StartApp("\"EveningEnabled\":false");
        Check("dark app: black is navy, white is soft grey", 0x282C34, 0xABB2BF);
        Color[] c = Read();
        Report("dark app: red, green, blue recognisable", c[2].R > c[2].G + 40 && c[3].G > c[3].R + 40 && c[4].B > c[4].R + 40, Text(c));
        Front(navy);
        Check("already-navy app: untouched", 0x000000, 0xFFFFFF);
        Report("already-navy app: #282C34 stays #282C34", Near(Read()[5], 0x282C34), Text(Read()));
        Front(light);
        Check("light app: black is grey, white is navy", 0xABB2BF, 0x282C34);
        Front(video);
        Check("video app: true colours", 0x000000, 0xFFFFFF);
        SmoothSwitch(plain);
        Check("leaving video: effect returns", 0x282C34, 0xABB2BF);
        for (int i = 1; i <= 5; i++)
        {
            Front(video);
            Check("back and forth " + i + ": video", 0x000000, 0xFFFFFF);
            Front(light);
            Check("back and forth " + i + ": light app", 0xABB2BF, 0x282C34);
        }

        SetForegroundWindow(FindWindow("Shell_TrayWnd", null));
        Front(video);
        Unlock();
        SetForegroundWindow(FindWindow("Shell_TrayWnd", null));
        Thread.Sleep(700);
        Check("taskbar over video: no flicker back to navy", 0x000000, 0xFFFFFF);
        Front(plain);
        Stop(app);
    }

    private static void Safety()
    {
        StartApp("\"EveningEnabled\":false");
        Press(Keys.N);
        Check("shortcut: off", 0x000000, 0xFFFFFF);
        Press(Keys.N);
        Check("shortcut: on", 0x282C34, 0xABB2BF);
        Press(Keys.R);
        Check("emergency shortcut", 0x000000, 0xFFFFFF);
        Press(Keys.N);
        Check("on again after emergency", 0x282C34, 0xABB2BF);

        app.Kill();
        app.WaitForExit();
        Thread.Sleep(300);
        Check("killed: normal colours", 0x000000, 0xFFFFFF);

        StartApp("\"EveningEnabled\":false");
        Check("restarted", 0x282C34, 0xABB2BF);
        foreach (ProcessThread t in app.Threads)
        {
            SuspendThread(OpenThread(2, false, (uint)t.Id)); // freeze only the first (UI) thread
            break;
        }
        Press(Keys.R);
        Thread.Sleep(1200);
        Check("frozen app: emergency shortcut still works", 0x000000, 0xFFFFFF);
        Report("frozen app: it closed itself", app.HasExited, "");
    }

    private static void Evening()
    {
        DateTime now = DateTime.Now;
        int start = (now.Hour * 60 + now.Minute + 1439) % 1440, end = (start + 120) % 1440;
        StartApp("\"EveningStart\":" + start + ",\"EveningEnd\":" + end + ",\"EveningDim\":20,\"EveningWarmth\":100");
        Color[] evening = Read();
        Report("evening: navy is dimmed but keeps its hue", Near(evening[0], 0x20232A), Text(evening));
        Report("evening: white is warm", evening[1].B < evening[1].R - 25, Text(evening));
        Stop(app);

        // Starts as evening and ends on the minute: the running app must notice by itself.
        // The wait is at least 35 s, so it also covers the idle cost including a 30-second tick.
        now = DateTime.Now;
        end = now.Hour * 60 + now.Minute + (now.Second <= 20 ? 1 : 2);
        end %= 1440;
        StartApp("\"EveningStart\":" + (end + 1380) % 1440 + ",\"EveningEnd\":" + end + ",\"EveningDim\":20");
        bool wasDim = Near(Read()[0], 0x20232A);
        app.Refresh();
        TimeSpan cpu = app.TotalProcessorTime;
        Stopwatch wait = Stopwatch.StartNew();
        while (Near(ReadOne(0), 0x20232A) && wait.Elapsed.TotalSeconds < 110) Thread.Sleep(250);
        double seconds = wait.Elapsed.TotalSeconds;
        app.Refresh();
        double ms = (app.TotalProcessorTime - cpu).TotalMilliseconds;
        Report("idle uses under 0.5% of one core", ms < seconds * 5,
            ms + " ms CPU in " + (int)seconds + " s, " + app.PrivateMemorySize64 / 1048576 + " MB private memory");
        Thread.Sleep(3500);
        Check("evening ended by itself", 0x282C34, 0xABB2BF);
        Report("evening was active before", wasDim && seconds < 110, "ended at " + DateTime.Now.ToString("HH:mm:ss"));
    }

    /// <summary>Samples white during a mode change; it must move one way only, in small steps.</summary>
    private static void SmoothSwitch(Process to)
    {
        Unlock();
        SetForegroundWindow(to.MainWindowHandle);
        List<int> levels = new List<int>();
        Stopwatch w = Stopwatch.StartNew();
        while (w.ElapsedMilliseconds < 700) levels.Add(ReadOne(1).R);
        int biggest = 0, back = 0, distinct = 1;
        for (int i = 1; i < levels.Count; i++)
        {
            biggest = Math.Max(biggest, levels[i - 1] - levels[i]);
            back = Math.Max(back, levels[i] - levels[i - 1]);
            if (levels[i] != levels[i - 1]) distinct++;
        }
        Report("switch is a smooth fade", back <= 1 && distinct >= 5,
            levels.Count + " samples, " + distinct + " levels, biggest step " + biggest + ", backwards " + back);
    }

    // ---- Helpers ----

    private static Process OpenWindow(string name)
    {
        string exe = Path.Combine(root, name + ".exe");
        File.Copy(Application.ExecutablePath, exe, true);
        Process p = Process.Start(new ProcessStartInfo(exe, "window") { UseShellExecute = false });
        windows.Add(p);
        while (p.MainWindowHandle == IntPtr.Zero) { Thread.Sleep(50); p.Refresh(); }
        return p;
    }

    private static void StartApp(string settings)
    {
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "settings.json"), "{" + settings + ",\"Rules\":[" +
            "{\"Exe\":\"navy-app.exe\",\"Mode\":1},{\"Exe\":\"light-app.exe\",\"Mode\":2},{\"Exe\":\"video-app.exe\",\"Mode\":3}]}");
        string exe = Path.Combine(root, @"..\dist\NavyNight.exe");
        app = Process.Start(new ProcessStartInfo(exe, "--startup --data \"" + data + "\"") { UseShellExecute = false });
        Stopwatch w = Stopwatch.StartNew();
        while (Near(ReadOne(1), 0xFFFFFF) && !app.HasExited && w.ElapsedMilliseconds < 8000) Thread.Sleep(20);
        long shown = w.ElapsedMilliseconds;
        Thread.Sleep(1500); // let the rest of the app finish loading
        Report("app started", !app.HasExited && shown < 8000, app.HasExited ? "exit code " + app.ExitCode : "colours after " + shown + " ms");
    }

    private static void Stop(Process p)
    {
        if (p == null || p.HasExited) return;
        p.Kill();
        p.WaitForExit();
        Thread.Sleep(200);
    }

    /// <summary>Windows lets the program that sent the last key change the front window. Key 0xE8 is unassigned.</summary>
    private static void Unlock()
    {
        keybd_event(0xE8, 0, 0, UIntPtr.Zero);
        keybd_event(0xE8, 0, 2, UIntPtr.Zero);
    }

    private static void Front(Process p)
    {
        for (int i = 0; i < 10 && GetForegroundWindow() != p.MainWindowHandle; i++)
        {
            Unlock();
            SetForegroundWindow(p.MainWindowHandle);
            Thread.Sleep(50);
        }
        Thread.Sleep(700);
        if (GetForegroundWindow() != p.MainWindowHandle)
            Report("keep " + p.ProcessName + " in front", false, "someone else took focus: " + FrontName());
    }

    private static string FrontName()
    {
        uint pid;
        GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        try { return Process.GetProcessById((int)pid).ProcessName; }
        catch (ArgumentException) { return "none"; }
    }

    private static void Press(Keys key)
    {
        byte[] all = { 0x11, 0x12, 0x10, (byte)key };
        foreach (byte k in all) keybd_event(k, 0, 0, UIntPtr.Zero);
        Array.Reverse(all);
        foreach (byte k in all) keybd_event(k, 0, 2, UIntPtr.Zero);
        Thread.Sleep(600);
    }

    private static Color[] Read()
    {
        Color[] c = new Color[Swatches.Length];
        for (int i = 0; i < c.Length; i++) c[i] = ReadOne(i);
        return c;
    }

    private static Color ReadOne(int i)
    {
        using (Bitmap b = new Bitmap(1, 1))
        using (Graphics g = Graphics.FromImage(b))
        {
            g.CopyFromScreen(Left + i * Cell + Cell / 2, Top + Cell / 2, 0, 0, new Size(1, 1));
            return b.GetPixel(0, 0);
        }
    }

    private static bool Near(Color c, int rgb)
    {
        Color w = Color.FromArgb(rgb);
        return Math.Abs(c.R - w.R) <= 2 && Math.Abs(c.G - w.G) <= 2 && Math.Abs(c.B - w.B) <= 2;
    }

    private static void Check(string name, int black, int white)
    {
        Color[] c = Read();
        Report(name, Near(c[0], black) && Near(c[1], white), Text(c) + " front: " + FrontName());
    }

    private static string Text(Color[] c)
    {
        string s = "";
        foreach (Color x in c) s += " #" + (x.ToArgb() & 0xFFFFFF).ToString("X6");
        return s.Trim();
    }

    private static void Report(string name, bool ok, string detail)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + name + (detail == "" ? "" : "  [" + detail + "]"));
    }
}
