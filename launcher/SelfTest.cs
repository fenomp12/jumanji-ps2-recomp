// For testing without hands: JUMANJI_TEST is a list of steps run one after another on the window's thread, for example
//   "page=Graphics;wait=1;shot=C:\\x\\a.png;play;quit"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace JumanjiLauncher
{
    static class SelfTest
    {
        public static void Begin(LauncherForm form)
        {
            var plan = Environment.GetEnvironmentVariable("JUMANJI_TEST");
            if (string.IsNullOrEmpty(plan)) return;
            var steps = plan.Split(';');
            int at = 0;
            var timer = new Timer { Interval = 200 };
            timer.Tick += (s, e) =>
            {
                timer.Interval = 200;
                if (at >= steps.Length) { timer.Stop(); return; }
                var step = steps[at++].Trim();
                int eq = step.IndexOf('=');
                var name = eq < 0 ? step : step.Substring(0, eq);
                var value = eq < 0 ? "" : step.Substring(eq + 1);
                if (name == "wait") timer.Interval = Math.Max(1, (int)(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture) * 1000));
                else if (name == "shot")
                {
                    using (var b = new Bitmap(form.Width, form.Height))
                    {
                        form.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                        b.Save(value, ImageFormat.Png);
                    }
                }
                else if (name == "quit") form.Close();
                else form.TestStep(name, value);
            };
            timer.Start();
        }
    }

    partial class LauncherForm
    {
        public void TestStep(string name, string value)
        {
            switch (name)
            {
                case "page": ShowPage(value); break;
                case "scroll": foreach (var p in pages.Values) if (p.Visible) p.AutoScrollPosition = new Point(0, int.Parse(value)); break;
                case "setup": BeginSetup(value); break;
                case "update": InstallUpdate(); break;
                case "check": CheckForUpdate(true); break;
                case "play": Launch(); break;
                case "preset": ApplyPreset(value); break;
                case "killgame": if (running != null && !running.HasExited) running.Kill(); break;
                default: if (name.StartsWith("set.")) { S[name.Substring(4)] = value; RefreshAll(); } break;
            }
        }
    }
}
