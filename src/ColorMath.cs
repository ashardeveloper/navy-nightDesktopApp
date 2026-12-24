using System;
using System.Drawing;

namespace NavyNight
{
    /// <summary>What happens to the screen while a given app is in front.</summary>
    public enum AppMode
    {
        Navy = 0,     // black -> navy, white -> soft grey
        DimWarm = 1,  // for apps that are already navy: only dim and warmth
        Invert = 2,   // for light-only apps: white -> navy, black -> grey, hues kept
        Off = 3       // photos and video: true colours
    }

    public sealed class Preset
    {
        public readonly string Name;
        public readonly Color Background;

        public Preset(string name, int rgb)
        {
            Name = name;
            Background = Color.FromArgb(255, Color.FromArgb(rgb));
        }

        public static readonly Preset[] All =
        {
            new Preset("Editor navy", 0x282C34),
            new Preset("Midnight navy", 0x1A2336),
            new Preset("Slate grey", 0x2B2D30),
            new Preset("Soft black", 0x1A1B1E)
        };
    }

    /// <summary>Slider values that define the look. All values are 0..1 except TextBrightness.</summary>
    public struct Look
    {
        public Preset Preset;
        public float Strength;
        public float TextBrightness; // 1 = #ABB2BF
        public float Dim;
        public float Warmth;
    }

    /// <summary>
    /// Builds 5x5 matrices in the layout used by MagSetFullscreenColorEffect:
    /// [r g b a 1] * M, so the last row holds the constant offsets.
    /// </summary>
    public static class ColorMath
    {
        public static readonly Color TextColor = Color.FromArgb(0xAB, 0xB2, 0xBF);

        // Screen brightness lost per channel at full warmth. Red is untouched.
        private static readonly float[] WarmLoss = { 0f, 0.22f, 0.50f };
        private static readonly float[] Luma = { 0.299f, 0.587f, 0.114f };
        private const float MinContrast = 0.35f;

        public static float[] Identity()
        {
            float[] m = new float[25];
            for (int i = 0; i < 5; i++) m[i * 6] = 1f;
            return m;
        }

        public static float[] Build(AppMode mode, Look look)
        {
            if (mode == AppMode.Off) return Identity();

            float[] low, high;
            Endpoints(mode, look, out low, out high);

            float[] m = Identity();
            for (int c = 0; c < 3; c++)
            {
                float range = high[c] - low[c];
                if (mode == AppMode.Invert)
                {
                    // Flip luminance but keep the colour difference: out = in + 1 - 2*luma(in).
                    for (int j = 0; j < 3; j++)
                        m[j * 5 + c] = ((j == c ? 1f : 0f) - 2f * Luma[j]) * range;
                    m[20 + c] = high[c];
                }
                else
                {
                    m[c * 6] = range;
                    m[20 + c] = low[c];
                }
            }
            return m;
        }

        /// <summary>Where black (low) and white (high) land on screen, per channel.</summary>
        private static void Endpoints(AppMode mode, Look look, out float[] low, out float[] high)
        {
            float[] navy = Channels(look.Preset.Background);
            BaseEndpoints(mode, look, out low, out high);

            for (int c = 0; c < 3; c++)
            {
                // Warmth pivots on the navy background, so navy keeps its hue and only
                // colours brighter than it lose blue.
                float warmHigh = high[c] * (1f - WarmLoss[c] * look.Warmth);
                float k = Math.Max(MinContrast, (warmHigh - navy[c]) / (high[c] - navy[c]));
                if (WarmLoss[c] * look.Warmth <= 0f) k = 1f;

                float keep = 1f - look.Dim;
                low[c] = (navy[c] + (low[c] - navy[c]) * k) * keep;
                high[c] = (navy[c] + (high[c] - navy[c]) * k) * keep;
            }
        }

        private static void BaseEndpoints(AppMode mode, Look look, out float[] low, out float[] high)
        {
            low = new float[3];
            high = new float[] { 1f, 1f, 1f };
            if (mode == AppMode.DimWarm || mode == AppMode.Off) return;

            float[] navy = Channels(look.Preset.Background);
            float[] text = Channels(TextColor);
            for (int c = 0; c < 3; c++)
            {
                low[c] = navy[c] * look.Strength;
                high[c] = 1f + (text[c] * look.TextBrightness - 1f) * look.Strength;
            }
        }

        public static Color Apply(float[] m, Color color)
        {
            float[] v = Channels(color);
            float[] o = new float[3];
            for (int c = 0; c < 3; c++)
                o[c] = v[0] * m[c] + v[1] * m[5 + c] + v[2] * m[10 + c] + m[20 + c];
            return FromChannels(o);
        }

        /// <summary>
        /// The colour to draw so that it appears as <paramref name="wanted"/> once the effect
        /// is applied (before dim and warmth). Lets our own window stay navy, not double-navy.
        /// </summary>
        public static Color PreImage(AppMode mode, Look look, Color wanted)
        {
            if (mode == AppMode.Off || mode == AppMode.DimWarm) return wanted;

            float[] low, high;
            BaseEndpoints(mode, look, out low, out high);
            float[] v = Channels(wanted);
            for (int c = 0; c < 3; c++) v[c] = (v[c] - low[c]) / (high[c] - low[c]);

            if (mode == AppMode.Invert)
            {
                float luma = v[0] * Luma[0] + v[1] * Luma[1] + v[2] * Luma[2];
                for (int c = 0; c < 3; c++) v[c] += 1f - 2f * luma; // its own inverse
            }
            return FromChannels(v);
        }

        public static float[] Lerp(float[] a, float[] b, float t)
        {
            float[] m = new float[25];
            for (int i = 0; i < 25; i++) m[i] = a[i] + (b[i] - a[i]) * t;
            return m;
        }

        public static bool Same(float[] a, float[] b)
        {
            for (int i = 0; i < 25; i++)
                if (Math.Abs(a[i] - b[i]) > 0.0005f) return false;
            return true;
        }

        private static float[] Channels(Color c)
        {
            return new float[] { c.R / 255f, c.G / 255f, c.B / 255f };
        }

        private static Color FromChannels(float[] v)
        {
            return Color.FromArgb(ToByte(v[0]), ToByte(v[1]), ToByte(v[2]));
        }

        private static int ToByte(float v)
        {
            return (int)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 255f);
        }
    }
}
