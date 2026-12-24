using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NavyNight
{
    internal static class ModeText
    {
        public static string Name(AppMode mode)
        {
            switch (mode)
            {
                case AppMode.DimWarm: return "Dim + warm";
                case AppMode.Invert: return "Invert";
                case AppMode.Off: return "Off";
                default: return "Navy";
            }
        }

        public static string Help(AppMode mode)
        {
            switch (mode)
            {
                case AppMode.DimWarm: return "For apps that are already navy, like VS Code.";
                case AppMode.Invert: return "For light-only apps. White turns navy, black turns grey.";
                case AppMode.Off: return "For photos and video. Shows true colours.";
                default: return "The normal effect. Best for apps in dark mode.";
            }
        }
    }

    /// <summary>
    /// Colours of our own windows. While the navy effect is on screen these are the colours that
    /// turn into navy, otherwise navy itself, so the window looks the same either way.
    /// </summary>
    internal static class Theme
    {
        public static Color Back, Card, Line, Text, Muted, Accent;

        static Theme()
        {
            Use(AppMode.Off, new Look { Preset = Preset.All[0], Strength = 1f, TextBrightness = 1f });
        }

        public static void Use(AppMode mode, Look look)
        {
            Color navy = look.Preset.Background;
            Back = ColorMath.PreImage(mode, look, navy);
            Card = ColorMath.PreImage(mode, look, Mix(navy, ColorMath.TextColor, 0.09f));
            Line = ColorMath.PreImage(mode, look, Mix(navy, ColorMath.TextColor, 0.28f));
            Text = ColorMath.PreImage(mode, look, ColorMath.TextColor);
            Muted = ColorMath.PreImage(mode, look, Mix(navy, ColorMath.TextColor, 0.84f));
            Accent = ColorMath.PreImage(mode, look, Color.FromArgb(0x6C, 0x9F, 0xBF));
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Colours the title bar and scroll bars to match.</summary>
        public static void ApplyToWindow(Form form)
        {
            const int UseDarkMode = 20, CaptionColor = 35, CaptionText = 36;
            int dark = 1, back = ColorTranslator.ToWin32(Back), text = ColorTranslator.ToWin32(Text);
            Native.DwmSetWindowAttribute(form.Handle, UseDarkMode, ref dark, 4);
            Native.DwmSetWindowAttribute(form.Handle, CaptionColor, ref back, 4);
            Native.DwmSetWindowAttribute(form.Handle, CaptionText, ref text, 4);
        }
    }

    internal sealed class NavyMenuRenderer : ToolStripProfessionalRenderer
    {
        private sealed class Table : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
            public override Color MenuBorder { get { return Theme.Line; } }
            public override Color MenuItemBorder { get { return Theme.Line; } }
            public override Color MenuItemSelected { get { return Theme.Line; } }
            public override Color SeparatorDark { get { return Theme.Line; } }
            public override Color SeparatorLight { get { return Theme.Line; } }
        }

        public NavyMenuRenderer() : base(new Table()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Theme.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            int size = r.Height / 2;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Theme.Accent))
                e.Graphics.FillEllipse(b, r.X + (r.Width - size) / 2, r.Y + (r.Height - size) / 2, size, size);
        }
    }

    internal static class TrayIcons
    {
        /// <summary>A crescent moon: filled when on, outlined when off.</summary>
        public static Icon Create(bool on)
        {
            using (Bitmap bitmap = Draw(32, on))
            {
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(handle)) return (Icon)temp.Clone();
                }
                finally { Native.DestroyIcon(handle); }
            }
        }

        private static Bitmap Draw(int size, bool on)
        {
            Bitmap bitmap = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bitmap))
            using (GraphicsPath moon = Moon(size))
            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen outline = new Pen(Color.White, size / 14f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (on) g.FillPath(fill, moon);
                else g.DrawPath(outline, moon);
            }
            return bitmap;
        }

        private static GraphicsPath Moon(float s)
        {
            // Outer arc of a circle at the centre, closed by the arc of a circle up and right.
            GraphicsPath path = new GraphicsPath();
            path.AddArc(s * 0.10f, s * 0.10f, s * 0.80f, s * 0.80f, 0, 270);
            path.AddBezier(s * 0.50f, s * 0.10f, s * 0.22f, s * 0.42f, s * 0.58f, s * 0.78f, s * 0.90f, s * 0.50f);
            path.CloseFigure();
            return path;
        }
    }
}
