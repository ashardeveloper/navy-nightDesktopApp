using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NavyNight;

internal static class UnitTests
{
    private static int failed, passed;

    private static void Check(string name, bool ok)
    {
        if (ok) passed++; else failed++;
        if (!ok) Console.WriteLine("FAIL  " + name);
    }

    private static bool Near(Color a, Color b, int tolerance)
    {
        return Math.Abs(a.R - b.R) <= tolerance && Math.Abs(a.G - b.G) <= tolerance && Math.Abs(a.B - b.B) <= tolerance;
    }

    private static Look MakeLook(int preset, float strength, float text, float dim, float warmth)
    {
        return new Look { Preset = Preset.All[preset], Strength = strength, TextBrightness = text, Dim = dim, Warmth = warmth };
    }

    private static Color Shown(AppMode mode, Look look, Color c)
    {
        return ColorMath.Apply(ColorMath.Build(mode, look), c);
    }

    private static void ColourTests()
    {
        for (int i = 0; i < Preset.All.Length; i++)
        {
            Look look = MakeLook(i, 1, 1, 0, 0);
            Color navy = Preset.All[i].Background;
            string name = Preset.All[i].Name;
            Check(name + ": black", Near(Shown(AppMode.Navy, look, Color.Black), navy, 0));
            Check(name + ": white", Near(Shown(AppMode.Navy, look, Color.White), ColorMath.TextColor, 0));
            Check(name + ": inverted white", Near(Shown(AppMode.Invert, look, Color.White), navy, 1));
            Check(name + ": inverted black", Near(Shown(AppMode.Invert, look, Color.Black), ColorMath.TextColor, 1));

            Look warm = MakeLook(i, 1, 1, 0, 1);
            Check(name + ": full warmth keeps navy", Near(Shown(AppMode.Navy, warm, Color.Black), navy, 1));
            Check(name + ": dim+warm keeps navy", Near(Shown(AppMode.DimWarm, warm, navy), navy, 1));
            Color white = Shown(AppMode.DimWarm, warm, Color.White);
            Check(name + ": warmth removes blue from white", white.R == 255 && white.B < 150 && white.G > white.B);
        }

        Look normal = MakeLook(0, 1, 1, 0, 0);
        foreach (AppMode mode in new[] { AppMode.Navy, AppMode.Invert })
        {
            Color r = Shown(mode, normal, Color.Red), g = Shown(mode, normal, Color.Lime), b = Shown(mode, normal, Color.Blue);
            Check(mode + ": red stays red", r.R > r.G + 40 && r.R > r.B + 40);
            Check(mode + ": green stays green", g.G > g.R + 40 && g.G > g.B + 40);
            Check(mode + ": blue stays blue", b.B > b.R + 40 && b.B > b.G + 40);
        }
        Check("off is untouched", Shown(AppMode.Off, MakeLook(0, 1, 1, .5f, 1), Color.White) == Color.FromArgb(255, 255, 255));
        Check("dim+warm at zero is untouched", ColorMath.Same(ColorMath.Build(AppMode.DimWarm, normal), ColorMath.Identity()));
        Check("strength 0 is untouched", ColorMath.Same(ColorMath.Build(AppMode.Navy, MakeLook(0, 0, 1, 0, 0)), ColorMath.Identity()));
        Color dimmed = Shown(AppMode.Navy, MakeLook(0, 1, 1, .5f, 0), Color.Black);
        Check("dim halves navy evenly", Near(dimmed, Color.FromArgb(20, 22, 26), 1));

        // The lightest and darkest settings must never cross over and hide text.
        for (int p = 0; p < Preset.All.Length; p++)
            foreach (float text in new[] { .6f, 1.3f })
                foreach (float strength in new[] { 0f, .5f, 1f })
                {
                    Look look = MakeLook(p, strength, text, .7f, 1);
                    Color dark = Shown(AppMode.Navy, look, Color.Black), light = Shown(AppMode.Navy, look, Color.White);
                    Check("text stays lighter than background", light.R > dark.R + 10 && light.G > dark.G + 8);
                }

        foreach (AppMode mode in new[] { AppMode.Navy, AppMode.Invert })
        {
            Color wanted = Color.FromArgb(0x50, 0x60, 0x70);
            Check(mode + ": own window colours survive", Near(Shown(mode, normal, ColorMath.PreImage(mode, normal, wanted)), wanted, 2));
        }
    }

    private static DateTime At(int hour, int minute)
    {
        return new DateTime(2026, 1, 1, hour, minute, 0);
    }

    private static void EveningTests()
    {
        Settings s = new Settings();
        Check("17:59 is day", !s.IsEvening(At(17, 59)));
        Check("18:00 is evening", s.IsEvening(At(18, 0)));
        Check("midnight is evening", s.IsEvening(At(0, 0)));
        Check("05:59 is evening", s.IsEvening(At(5, 59)));
        Check("06:00 is day", !s.IsEvening(At(6, 0)));
        s.EveningStart = 60;
        s.EveningEnd = 120;
        Check("range within one day", s.IsEvening(At(1, 30)) && !s.IsEvening(At(2, 0)) && !s.IsEvening(At(23, 0)));
        s.Dim = 50;
        Check("evening never brightens", s.LookAt(At(1, 30)).Dim == 0.5f);
        s.EveningEnabled = false;
        Check("evening can be off", !s.IsEvening(At(1, 30)));
    }

    private static void SettingsTests()
    {
        string folder = Path.Combine(Path.GetTempPath(), "NavyNightUnitTests");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        SettingsStore store = new SettingsStore(folder);
        Settings s = store.Load();
        Check("defaults", s.Enabled && s.EveningEnabled && s.EveningStart == 1080 && s.EveningEnd == 360);
        Check("default rules", s.ModeFor("CODE.EXE") == AppMode.DimWarm && s.ModeFor("vlc.exe") == AppMode.Off
            && s.ModeFor("explorer.exe") == AppMode.Navy && s.ModeFor(null) == AppMode.Navy);

        s.PresetIndex = 2;
        s.Warmth = 33;
        s.SetRule("old.exe", AppMode.Invert);
        Check("save", store.Save(s) == null && store.Save(s) == null);
        Settings again = store.Load();
        Check("round trip", again.PresetIndex == 2 && again.Warmth == 33 && again.ModeFor("old.exe") == AppMode.Invert);

        File.WriteAllText(Path.Combine(folder, "settings.json"), "{ broken");
        Check("damaged file gives defaults", store.Load().PresetIndex == 0);
        File.WriteAllText(Path.Combine(folder, "settings.json"),
            "{\"PresetIndex\":99,\"Dim\":500,\"Rules\":[null,{\"Exe\":\"\",\"Mode\":0},{\"Exe\":\"a.exe\",\"Mode\":9}]}");
        Settings repaired = store.Load();
        Check("bad values are repaired", repaired.PresetIndex == 3 && repaired.Dim == Settings.MaxDim && repaired.Rules.Count == 0);

        store.Delete();
        Check("uninstall leaves no folder", !Directory.Exists(folder));
    }

    private static void HotkeyTests()
    {
        Check("extension keys refused", Hotkey.Problem(Keys.Alt | Keys.Shift | Keys.D) != null
            && Hotkey.Problem(Keys.Alt | Keys.Shift | Keys.S) != null);
        Check("plain letter refused", Hotkey.Problem(Keys.N) != null && Hotkey.Problem(Keys.Shift | Keys.N) != null);
        Check("emergency key refused", Hotkey.Problem(EmergencyGuard.Choices[0]) != null);
        Check("default accepted", Hotkey.Problem(Hotkey.DefaultToggle) == null);
        Check("text", Hotkey.Text(Hotkey.DefaultToggle) == "Ctrl+Alt+Shift+N" && Hotkey.Text(Keys.Control | Keys.D5) == "Ctrl+5");
    }

    private static int Main()
    {
        ColourTests();
        EveningTests();
        SettingsTests();
        HotkeyTests();
        Console.WriteLine("Unit tests: " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
