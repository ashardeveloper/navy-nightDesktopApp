using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NavyNight
{
    /// <summary>Base for flat controls: double buffered, keyboard focusable, themed.</summary>
    internal abstract class FlatControl : Control
    {
        protected bool Hover;

        protected FlatControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        protected float K { get { return DeviceDpi / 96f; } }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            Draw(e.Graphics);
        }

        protected abstract void Draw(Graphics g);

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new PressAccess(this);
        }

        /// <summary>Lets screen readers press the control.</summary>
        protected class PressAccess : ControlAccessibleObject
        {
            private readonly FlatControl owner;
            public PressAccess(FlatControl owner) : base(owner) { this.owner = owner; }
            public override string DefaultAction { get { return "Press"; } }
            public override void DoDefaultAction() { owner.OnClick(EventArgs.Empty); }
        }

        protected static void Fill(Graphics g, Rectangle r, int radius, Color color)
        {
            using (GraphicsPath p = Theme.Round(r, radius))
            using (SolidBrush b = new SolidBrush(color)) g.FillPath(b, p);
        }

        protected static void Outline(Graphics g, Rectangle r, int radius, Color color, float width)
        {
            using (GraphicsPath p = Theme.Round(r, radius))
            using (Pen pen = new Pen(color, width)) g.DrawPath(pen, p);
        }
    }

    internal sealed class FlatButton : FlatControl
    {
        private bool selected;

        /// <summary>Optional colour sample shown above the text.</summary>
        public Color? Swatch;

        public FlatButton(string text)
        {
            Text = text;
            AccessibleRole = AccessibleRole.PushButton;
        }

        public bool Selected
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void Draw(Graphics g)
        {
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            int radius = (int)(6 * K);
            Fill(g, r, radius, selected || Hover ? Theme.Line : Theme.Card);
            if (selected || Focused) Outline(g, r, radius, Theme.Accent, (Focused ? 2f : 1f) * K);

            Rectangle textArea = r;
            if (Swatch.HasValue)
            {
                int pad = (int)(8 * K), height = (int)(22 * K);
                Rectangle sample = new Rectangle(pad, pad, Width - 2 * pad - 1, height);
                Fill(g, sample, (int)(4 * K), Swatch.Value);
                Outline(g, sample, (int)(4 * K), Theme.Muted, 1f);
                textArea = new Rectangle(r.X, sample.Bottom, r.Width, r.Bottom - sample.Bottom);
            }
            TextRenderer.DrawText(g, Text, Font, textArea, Enabled ? Theme.Text : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class FlatSwitch : FlatControl
    {
        private bool on;
        public event Action<bool> Switched;

        public FlatSwitch()
        {
            AccessibleRole = AccessibleRole.CheckButton;
        }

        public bool On
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
                Invalidate();
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new SwitchAccess(this);
        }

        private sealed class SwitchAccess : PressAccess
        {
            private readonly FlatSwitch owner;
            public SwitchAccess(FlatSwitch owner) : base(owner) { this.owner = owner; }

            public override AccessibleStates State
            {
                get { return base.State | (owner.on ? AccessibleStates.Checked : AccessibleStates.None); }
            }

            public override string DefaultAction { get { return owner.on ? "Turn off" : "Turn on"; } }
        }

        protected override void OnClick(EventArgs e)
        {
            On = !On;
            if (Switched != null) Switched(on);
            base.OnClick(e);
        }

        protected override void Draw(Graphics g)
        {
            int w = (int)(40 * K), h = (int)(20 * K);
            Rectangle track = new Rectangle(Width - w - 3, (Height - h) / 2, w, h);
            Fill(g, track, h / 2, on ? Theme.Accent : Theme.Line);
            if (Focused) Outline(g, track, h / 2, Theme.Text, 1.5f * K);
            int gap = (int)(3 * K), knob = h - 2 * gap;
            using (SolidBrush b = new SolidBrush(on ? Theme.Back : Theme.Text))
                g.FillEllipse(b, on ? track.Right - knob - gap : track.X + gap, track.Y + gap, knob, knob);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, track.X, Height), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    internal sealed class FlatSlider : FlatControl
    {
        private readonly int min, max;
        private int value;
        public event Action<int> Moved;

        public FlatSlider(string text, int min, int max, int value)
        {
            Text = text;
            this.min = min;
            this.max = max;
            this.value = value;
            AccessibleRole = AccessibleRole.Slider;
        }

        public int Value { get { return value; } }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new SliderAccess(this);
        }

        private sealed class SliderAccess : ControlAccessibleObject
        {
            private readonly FlatSlider owner;
            public SliderAccess(FlatSlider owner) : base(owner) { this.owner = owner; }
            public override string Value { get { return owner.value + "%"; } set { } }
        }

        private int Knob { get { return (int)(16 * K); } }

        private void MoveTo(int next)
        {
            next = Math.Max(min, Math.Min(max, next));
            if (next == value) return;
            value = next;
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            Invalidate();
            if (Moved != null) Moved(value);
        }

        private void MoveToMouse(int x)
        {
            float t = (x - Knob / 2f) / (Width - Knob);
            MoveTo((int)Math.Round(min + t * (max - min)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) MoveToMouse(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button == MouseButtons.Left) MoveToMouse(e.X);
        }

        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: MoveTo(value - 1); break;
                case Keys.Right: case Keys.Up: MoveTo(value + 1); break;
                case Keys.PageDown: MoveTo(value - 10); break;
                case Keys.PageUp: MoveTo(value + 10); break;
                case Keys.Home: MoveTo(min); break;
                case Keys.End: MoveTo(max); break;
            }
            base.OnKeyDown(e);
        }

        protected override void Draw(Graphics g)
        {
            int labelHeight = (int)(22 * K);
            Rectangle label = new Rectangle(0, 0, Width, labelHeight);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Text, Font, label, Theme.Text, flags);
            TextRenderer.DrawText(g, value + "%", Font, label, Theme.Muted, flags | TextFormatFlags.Right);

            int y = labelHeight + (Height - labelHeight) / 2, thick = (int)(4 * K);
            float x = (value - min) / (float)(max - min) * (Width - Knob - 1);
            Fill(g, new Rectangle(Knob / 2, y - thick / 2, Width - Knob, thick), thick / 2, Theme.Line);
            if (x >= thick) Fill(g, new Rectangle(Knob / 2, y - thick / 2, (int)x, thick), thick / 2, Theme.Accent);
            using (SolidBrush b = new SolidBrush(Hover || Focused ? Theme.Text : Theme.Accent))
                g.FillEllipse(b, x, y - Knob / 2, Knob, Knob);
        }
    }
}
