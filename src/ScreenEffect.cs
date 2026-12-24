using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace NavyNight
{
    /// <summary>
    /// Owns the full-screen colour matrix. Windows drops the matrix by itself when this
    /// process ends for any reason, so colours cannot stay stuck after a crash.
    /// </summary>
    internal sealed class ScreenEffect : IDisposable
    {
        private readonly Timer timer = new Timer();
        private readonly Stopwatch clock = new Stopwatch();
        private float[] from = ColorMath.Identity();
        private float[] target = ColorMath.Identity();
        private float[] shown = ColorMath.Identity();
        private int duration;
        private bool ready;

        public ScreenEffect()
        {
            ready = Native.MagInitialize();
            timer.Interval = 15;
            timer.Tick += delegate { Step(); };
        }

        public bool Ready { get { return ready; } }

        /// <summary>Glides to a new matrix, starting from whatever is on screen right now.</summary>
        public void FadeTo(float[] matrix, int milliseconds)
        {
            if (ColorMath.Same(matrix, target) && (timer.Enabled || ColorMath.Same(shown, target))) return;
            target = matrix;
            from = shown;
            duration = milliseconds;
            if (milliseconds <= 0)
            {
                timer.Stop();
                Show(target);
                return;
            }
            clock.Restart();
            timer.Start();
        }

        private void Step()
        {
            float t = Math.Min(1f, clock.ElapsedMilliseconds / (float)duration);
            if (t >= 1f) timer.Stop();
            Show(t >= 1f ? target : ColorMath.Lerp(from, target, t * t * (3f - 2f * t)));
        }

        private void Show(float[] matrix)
        {
            shown = matrix;
            if (ready) Native.MagSetFullscreenColorEffect(matrix);
        }

        /// <summary>True when the screen shows a different matrix than ours.</summary>
        public bool WasOverwritten()
        {
            float[] actual = new float[25];
            return ready && !timer.Enabled
                && Native.MagGetFullscreenColorEffect(actual)
                && !ColorMath.Same(actual, shown);
        }

        /// <summary>Sends the current matrix again, e.g. after sleep or a display change.</summary>
        public void Reapply()
        {
            if (!timer.Enabled) Show(target);
        }

        public void Dispose()
        {
            timer.Dispose();
            if (!ready) return;
            Show(ColorMath.Identity());
            Native.MagUninitialize();
            ready = false;
        }
    }
}
