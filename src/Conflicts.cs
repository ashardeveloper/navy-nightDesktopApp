using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;

namespace NavyNight
{
    /// <summary>Looks for Windows features that also change screen colours. Read-only.</summary>
    internal static class Conflicts
    {
        public const string Magnifier = "Windows Magnifier is open. Both can run together, but Magnifier's own Invert colours option may change the result.";
        public const string ColorFilter = "Windows Color filters are on. They change colours too, so the screen may not match your choice. Turn them off in Settings > Accessibility > Color filters.";
        public const string NightLight = "Night light is on. It adds to Navy Night's warmth, so use only one of them.";
        public const string Hdr = "HDR is on. Colours may differ from the ones you picked. If they look wrong, turn HDR off.";
        public const string Blocked = "Another program already controls the screen colours, so Navy Night cannot show its own. Close that program and the colours return within 30 seconds.";

        public static List<string> Find()
        {
            List<string> found = new List<string>();
            if (MagnifierRunning()) found.Add(Magnifier);
            if (ColorFilterOn()) found.Add(ColorFilter);
            if (NightLightOn()) found.Add(NightLight);
            if (HdrOn()) found.Add(Hdr);
            return found;
        }

        private static bool MagnifierRunning()
        {
            Process[] all = Process.GetProcessesByName("Magnify");
            foreach (Process p in all) p.Dispose();
            return all.Length > 0;
        }

        private static bool ColorFilterOn()
        {
            object value = Read(@"Software\Microsoft\ColorFiltering", "Active");
            return value is int && (int)value == 1;
        }

        private static bool NightLightOn()
        {
            // Undocumented blob: byte 18 is 0x15 while Night light is active, 0x13 while it is not.
            byte[] data = Read(@"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\" +
                @"default$windows.data.bluelightreduction.bluelightreductionstate\" +
                "windows.data.bluelightreduction.bluelightreductionstate", "Data") as byte[];
            return data != null && data.Length > 18 && data[18] == 0x15;
        }

        private static object Read(string path, string name)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path))
                return key == null ? null : key.GetValue(name);
        }

        private static bool HdrOn()
        {
            const uint OnlyActivePaths = 2;
            const int PathSize = 72, ModeSize = 64, TargetOffset = 20;
            const int GetAdvancedColorInfo = 9, PacketSize = 32;

            uint paths, modes;
            if (Native.GetDisplayConfigBufferSizes(OnlyActivePaths, out paths, out modes) != 0) return false;
            byte[] pathArray = new byte[paths * PathSize];
            byte[] modeArray = new byte[modes * ModeSize];
            if (Native.QueryDisplayConfig(OnlyActivePaths, ref paths, pathArray, ref modes, modeArray, IntPtr.Zero) != 0) return false;

            for (int i = 0; i < paths; i++)
            {
                byte[] packet = new byte[PacketSize];
                BitConverter.GetBytes(GetAdvancedColorInfo).CopyTo(packet, 0);
                BitConverter.GetBytes(PacketSize).CopyTo(packet, 4);
                // Adapter LUID (8 bytes) followed by target id (4 bytes).
                Array.Copy(pathArray, i * PathSize + TargetOffset, packet, 8, 12);
                if (Native.DisplayConfigGetDeviceInfo(packet) != 0) continue;
                bool enabled = (packet[20] & 2) != 0;
                if (enabled) return true;
            }
            return false;
        }
    }
}
