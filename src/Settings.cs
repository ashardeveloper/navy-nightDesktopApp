using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace NavyNight
{
    [DataContract]
    public sealed class AppRule
    {
        [DataMember] public string Exe;
        [DataMember] public AppMode Mode;

        public AppRule(string exe, AppMode mode)
        {
            Exe = exe;
            Mode = mode;
        }
    }

    /// <summary>Everything the user can change. Percent values are whole numbers.</summary>
    [DataContract]
    public sealed class Settings
    {
        public const int MaxDim = 70;
        public const int MinText = 60;
        public const int MaxText = 130;

        [DataMember] public bool Enabled;
        [DataMember] public int PresetIndex;
        [DataMember] public int Strength;
        [DataMember] public int TextBrightness;
        [DataMember] public int Dim;
        [DataMember] public int Warmth;

        [DataMember] public bool EveningEnabled;
        [DataMember] public int EveningStart; // minutes after midnight
        [DataMember] public int EveningEnd;
        [DataMember] public int EveningDim;
        [DataMember] public int EveningWarmth;

        [DataMember] public Keys ToggleHotkey;
        [DataMember] public List<AppRule> Rules;

        public Settings()
        {
            SetDefaults();
        }

        [OnDeserializing]
        private void BeforeLoad(StreamingContext context)
        {
            SetDefaults(); // fields missing from the file keep their default
        }

        private void SetDefaults()
        {
            Enabled = true;
            PresetIndex = 0;
            Strength = 100;
            TextBrightness = 100;
            Dim = 0;
            Warmth = 0;
            EveningEnabled = true;
            EveningStart = 18 * 60;
            EveningEnd = 6 * 60;
            EveningDim = 25;
            EveningWarmth = 40;
            ToggleHotkey = Hotkey.DefaultToggle;
            Rules = new List<AppRule>
            {
                new AppRule("Code.exe", AppMode.DimWarm),
                new AppRule("chrome.exe", AppMode.DimWarm),
                new AppRule("vlc.exe", AppMode.Off),
                new AppRule("Photos.exe", AppMode.Off),
                new AppRule("Photoshop.exe", AppMode.Off),
                new AppRule("Microsoft.Media.Player.exe", AppMode.Off)
            };
        }

        /// <summary>Repairs values from a hand-edited or damaged file.</summary>
        public void Normalize()
        {
            PresetIndex = Clamp(PresetIndex, 0, Preset.All.Length - 1);
            Strength = Clamp(Strength, 0, 100);
            TextBrightness = Clamp(TextBrightness, MinText, MaxText);
            Dim = Clamp(Dim, 0, MaxDim);
            Warmth = Clamp(Warmth, 0, 100);
            EveningStart = Clamp(EveningStart, 0, 1439);
            EveningEnd = Clamp(EveningEnd, 0, 1439);
            EveningDim = Clamp(EveningDim, 0, MaxDim);
            EveningWarmth = Clamp(EveningWarmth, 0, 100);
            if (Hotkey.Problem(ToggleHotkey) != null) ToggleHotkey = Hotkey.DefaultToggle;

            if (Rules == null) Rules = new List<AppRule>();
            Rules.RemoveAll(delegate(AppRule r)
            {
                return r == null || string.IsNullOrWhiteSpace(r.Exe) || !Enum.IsDefined(typeof(AppMode), r.Mode);
            });
        }

        public AppRule FindRule(string exe)
        {
            return Rules.Find(delegate(AppRule r)
            {
                return string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase);
            });
        }

        public AppMode ModeFor(string exe)
        {
            AppRule rule = exe == null ? null : FindRule(exe);
            return rule == null ? AppMode.Navy : rule.Mode;
        }

        public void SetRule(string exe, AppMode mode)
        {
            AppRule rule = FindRule(exe);
            if (rule == null) Rules.Add(new AppRule(exe, mode));
            else rule.Mode = mode;
        }

        public bool IsEvening(DateTime now)
        {
            if (!EveningEnabled || EveningStart == EveningEnd) return false;
            int minute = now.Hour * 60 + now.Minute;
            return EveningStart < EveningEnd
                ? minute >= EveningStart && minute < EveningEnd
                : minute >= EveningStart || minute < EveningEnd; // crosses midnight
        }

        public Look LookAt(DateTime now)
        {
            bool evening = IsEvening(now);
            Look look = new Look();
            look.Preset = Preset.All[PresetIndex];
            look.Strength = Strength / 100f;
            look.TextBrightness = TextBrightness / 100f;
            look.Dim = (evening ? Math.Max(Dim, EveningDim) : Dim) / 100f;
            look.Warmth = (evening ? Math.Max(Warmth, EveningWarmth) : Warmth) / 100f;
            return look;
        }

        private static int Clamp(int v, int min, int max)
        {
            return Math.Max(min, Math.Min(max, v));
        }
    }

    /// <summary>Loads and saves settings.json in one folder that uninstall can delete.</summary>
    public sealed class SettingsStore
    {
        private readonly string folder;
        private readonly string file;

        public SettingsStore(string customFolder)
        {
            folder = customFolder ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NavyNight");
            file = Path.Combine(folder, "settings.json");
        }

        public Settings Load()
        {
            Settings settings = null;
            try
            {
                if (File.Exists(file))
                    using (FileStream s = File.OpenRead(file))
                        settings = (Settings)Serializer().ReadObject(s);
            }
            catch (SerializationException) { } // damaged file: start from defaults
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            if (settings == null) settings = new Settings();
            settings.Normalize();
            return settings;
        }

        /// <summary>Returns an error message, or null when saved.</summary>
        public string Save(Settings settings)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string temp = file + ".tmp";
                using (FileStream s = File.Create(temp)) Serializer().WriteObject(s, settings);
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
                return null;
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
        }

        public void Delete()
        {
            File.Delete(file);
            File.Delete(file + ".tmp");
            // Only remove the folder when nothing else lives in it.
            if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0)
                Directory.Delete(folder);
        }

        private static DataContractJsonSerializer Serializer()
        {
            return new DataContractJsonSerializer(typeof(Settings));
        }
    }
}
