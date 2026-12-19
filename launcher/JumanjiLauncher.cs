// Jumanji Recomp: launcher. C# 5 / .NET Framework 4 (compiled by build.cmd with the csc.exe that ships with Windows).
// Writes the options to launcher.ini next to the .exe and starts ps2run.exe with them as environment variables.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace JumanjiLauncher
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(18, 24, 20);
        public static readonly Color Panel = Color.FromArgb(26, 34, 28);
        public static readonly Color Card = Color.FromArgb(34, 45, 37);
        public static readonly Color Line = Color.FromArgb(52, 68, 56);
        public static readonly Color Text = Color.FromArgb(232, 238, 226);
        public static readonly Color Dim = Color.FromArgb(150, 166, 148);
        public static readonly Color Accent = Color.FromArgb(214, 170, 62);
        public static readonly Color AccentDark = Color.FromArgb(150, 112, 30);
        public static readonly Color Green = Color.FromArgb(70, 140, 80);
        public static Font F(float size, FontStyle style = FontStyle.Regular) { return new Font("Segoe UI", size, style); }
    }

    class Option
    {
        public string Value;
        public string Label;
        public Option(string v, string l) { Value = v; Label = l; }
        public override string ToString() { return Label; }
    }

    class Settings
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        readonly string path;
        public static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
        {
            {"display", "window"}, {"aspect", "auto"}, {"backend", "auto"}, {"vsync", "mailbox"}, {"latency", "0"}, {"gpu", "high"},
            {"overscan", "0"}, {"fps_counter", "0"},
            {"quality", "auto"}, {"scale", "1"}, {"upscaler", "fsr"}, {"look", "sharp_edges"}, {"aa", "fxaa"}, {"sharpen", "25"}, {"sharp2d", "1"},
            {"filter", "none"}, {"scanlines", "35"}, {"gamma", "100"}, {"brightness", "0"}, {"contrast", "100"}, {"saturation", "100"},
            {"deinterlace", "1"}, {"mipmaps", "1"},
            {"fps", "auto"}, {"adapt", "1"}, {"every_frame", "1"}, {"speed", "100"}, {"pace", "auto"}, {"ee_speed", "100"}, {"vu_thread", "1"},
            {"multitap", "1"}, {"deadzone", "8"}, {"trigger", "6"}, {"rumble", "100"}, {"layout", "xbox"}, {"generic", "1"}, {"background", "0"},
            {"volume", "100"}, {"stretch", "1"}, {"reverb", "1"},
            {"tex_dump", "0"}, {"tex_hd", "0"}, {"tex_reload", "0"},
            {"language", "en"}, {"extra_env", ""}, {"update_check", "1"}, {"preset", "balanced"}
        };
        public Settings(string path)
        {
            this.path = path;
            foreach (var kv in Defaults) Values[kv.Key] = kv.Value;
            Load();
        }
        public void Load()
        {
            if (File.Exists(path))
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    Values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim().Replace("\\n", "\n");
                }
            Values.Remove("fps50");  // (an older option: the frame rate has its own now)
            if (!new[] { "50", "75", "100", "125", "150", "200", "300", "unlimited" }.Contains(this["speed"])) this["speed"] = "100";
        }
        public string this[string key]
        {
            get { string v; return Values.TryGetValue(key, out v) ? v : ""; }
            set { Values[key] = value; }
        }
        public int Int(string key) { int v; return int.TryParse(this[key], out v) ? v : 0; }
        public bool On(string key) { return this[key] == "1"; }
        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Jumanji Recomp launcher options (written by the launcher; delete this file to reset them)");
            foreach (var kv in Values.OrderBy(k => k.Key)) sb.AppendLine(kv.Key + " = " + kv.Value.Replace("\r", "").Replace("\n", "\\n"));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }

    // --- controls in the dark style ---
    class FlatButton : Button
    {
        public bool Primary;
        public FlatButton(string text, bool primary = false)
        {
            Text = text;
            Primary = primary;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = primary ? 0 : 1;
            FlatAppearance.BorderColor = Theme.Line;
            BackColor = primary ? Theme.Accent : Theme.Card;
            ForeColor = primary ? Color.FromArgb(30, 22, 6) : Theme.Text;
            FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(236, 194, 84) : Theme.Line;
            FlatAppearance.MouseDownBackColor = primary ? Theme.AccentDark : Theme.Panel;
            Font = Theme.F(primary ? 13f : 9.5f, primary ? FontStyle.Bold : FontStyle.Regular);
            Cursor = Cursors.Hand;
            Height = primary ? 48 : 32;
        }
    }

    // The system draws a white box for a closed list even when its colours are dark: this one draws itself.
    class DarkCombo : ComboBox
    {
        public DarkCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 22;
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
            Font = Theme.F(10f);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            SelectedIndexChanged += (s, e) => Invalidate();
            GotFocus += (s, e) => Invalidate();
            LostFocus += (s, e) => Invalidate();
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool on = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(on ? Theme.Line : Theme.Card)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height), on ? Theme.Accent : Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Card);
            using (var pen = new Pen(Focused ? Theme.AccentDark : Theme.Line)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(g, SelectedItem == null ? "" : SelectedItem.ToString(), Font, new Rectangle(8, 0, Width - 34, Height), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = Width - 16, y = Height / 2f;
            using (var pen = new Pen(Theme.Accent, 1.8f)) g.DrawLines(pen, new[] { new PointF(x - 4.5f, y - 2), new PointF(x, y + 2.5f), new PointF(x + 4.5f, y - 2) });
        }
    }

    class NavButton : Button
    {
        public bool Selected;
        public NavButton(string text)
        {
            Text = "   " + text;
            TextAlign = ContentAlignment.MiddleLeft;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            FlatAppearance.MouseOverBackColor = Theme.Card;
            BackColor = Theme.Panel;
            ForeColor = Theme.Dim;
            Font = Theme.F(10.5f);
            Height = 42;
            Dock = DockStyle.Top;
            Cursor = Cursors.Hand;
        }
        public void SetSelected(bool on)
        {
            Selected = on;
            BackColor = on ? Theme.Card : Theme.Panel;
            ForeColor = on ? Theme.Accent : Theme.Dim;
            Font = Theme.F(10.5f, on ? FontStyle.Bold : FontStyle.Regular);
        }
    }

    class Page : FlowLayoutPanel
    {
        public Page()
        {
            Dock = DockStyle.Fill;
            AutoScroll = true;
            FlowDirection = FlowDirection.TopDown;
            WrapContents = false;
            Padding = new Padding(26, 18, 26, 18);
            BackColor = Theme.Back;
            HandleCreated += (s, e) => Native.Dark(Handle);
        }
        public int RowWidth { get { return Math.Max(400, ClientSize.Width - 70); } }
    }

    static class Native
    {
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [StructLayout(LayoutKind.Sequential)]
        public struct XINPUT_STATE { public uint dwPacketNumber; public ushort wButtons; public byte bLeftTrigger, bRightTrigger; public short sThumbLX, sThumbLY, sThumbRX, sThumbRY; }
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] public static extern int XInputGetState(int index, out XINPUT_STATE state);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct JOYCAPSW
        {
            public ushort wMid, wPid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname;
            public uint wXmin, wXmax, wYmin, wYmax, wZmin, wZmax, wNumButtons, wPeriodMin, wPeriodMax, wRmin, wRmax, wUmin, wUmax, wVmin, wVmax, wCaps, wMaxAxes, wNumAxes, wMaxButtons;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szRegKey;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szOEMVxD;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct JOYINFO { public uint wXpos, wYpos, wZpos, wButtons; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        public static void Dark(IntPtr window) { try { SetWindowTheme(window, "DarkMode_Explorer", null); } catch { } }  // dark scroll bars
        public static void DarkTitle(IntPtr window) { int on = 1; try { DwmSetWindowAttribute(window, 20, ref on, 4); } catch { } }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAY_DEVICEW
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplayDevicesW(string device, uint index, ref DISPLAY_DEVICEW d, uint flags);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODEW
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public uint dmFields;
            public int dmPositionX, dmPositionY;
            public uint dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency, dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplaySettingsW(string device, int mode, ref DEVMODEW m);
        [DllImport("winmm.dll")] public static extern int joyGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] public static extern int joyGetDevCapsW(IntPtr id, ref JOYCAPSW caps, int size);
        [DllImport("winmm.dll")] public static extern int joyGetPos(int id, ref JOYINFO info);
    }

    partial class LauncherForm : Form
    {
        readonly string root, settingsPath;
        readonly Settings S;
        readonly Panel content = new Panel();
        readonly Panel nav = new Panel();
        readonly Dictionary<string, Page> pages = new Dictionary<string, Page>();
        readonly List<NavButton> navButtons = new List<NavButton>();
        readonly List<Action> refreshers = new List<Action>();
        Label status;
        ComboBox presetBox;
        bool loading;
        DataGridView keyGrid;
        TextBox padList;
        Process running;

        public LauncherForm()
        {
            root = Paths.Root;
            try { Directory.CreateDirectory(Paths.Data); } catch { }
            settingsPath = Path.Combine(root, "launcher.ini");
            S = new Settings(settingsPath);

            Text = "Jumanji Recomp";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.F(9.5f);
            Size = new Size(1080, 760);
            MinimumSize = new Size(900, 620);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            HandleCreated += (s, e) => Native.DarkTitle(Handle);
            BuildLayout();
            BuildPages();
            ShowPage("Play");
            RefreshAll();
            AllowDrop = true;
            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += (s, e) => { var files = e.Data.GetData(DataFormats.FileDrop) as string[]; if (files != null && files.Length > 0) BeginSetup(files[0]); };
            FormClosing += (s, e) =>
            {
                if (setup == null) return;
                if (MessageBox.Show(this, "Setup is still running. Stop it and close?", "Jumanji", MessageBoxButtons.YesNo) != DialogResult.Yes) { e.Cancel = true; return; }
                setup.Cancel();
            };
        }

        // ---------------------------------------------------------------- layout
        void BuildLayout()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Theme.Panel };
            header.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using (var br = new LinearGradientBrush(header.ClientRectangle, Color.FromArgb(30, 52, 34), Theme.Panel, 0f))
                    g.FillRectangle(br, header.ClientRectangle);
                using (var f = new Font("Georgia", 30f, FontStyle.Bold))
                using (var shadow = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                using (var gold = new LinearGradientBrush(new Rectangle(0, 10, 10, 50), Color.FromArgb(250, 214, 110), Theme.AccentDark, 90f))
                {
                    g.DrawString("JUMANJI", f, shadow, 30, 14);
                    g.DrawString("JUMANJI", f, gold, 27, 11);
                }
                using (var f2 = Theme.F(10f))
                using (var dim = new SolidBrush(Theme.Dim))
                    g.DrawString("Native Windows recompilation  ·  SLES-54382 (PAL)", f2, dim, 32, 62);
                using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            header.Resize += (s, e) => header.Invalidate();

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 76, BackColor = Theme.Panel, Padding = new Padding(20, 14, 20, 14) };
            bottom.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0); };
            playButton = new FlatButton("▶  PLAY", true) { Width = 220, Dock = DockStyle.Right };
            playButton.Click += (s, e) => { if (Paths.Ready) Launch(); else if (setup == null) ChooseDisc(); };
            var save = new FlatButton("Save") { Width = 110, Dock = DockStyle.Right, Height = 48 };
            save.Click += (s, e) => { S.Save(); SetStatus("Options saved to launcher.ini"); };
            var spacer = new Panel { Width = 12, Dock = DockStyle.Right, BackColor = Theme.Panel };
            var presetLabel = new Label { Text = "Preset", ForeColor = Theme.Dim, AutoSize = false, Width = 60, Dock = DockStyle.Left, TextAlign = ContentAlignment.MiddleLeft };
            presetBox = MakeCombo(new[] {
                new Option("original", "Original (PS2 look)"), new Option("balanced", "Balanced"),
                new Option("quality", "Maximum quality"), new Option("performance", "Performance"), new Option("crt", "Retro CRT"), new Option("custom", "Custom") });
            presetBox.Width = 210;
            var presetHolder = new Panel { Width = 214, Dock = DockStyle.Left, BackColor = Theme.Panel };
            presetBox.Location = new Point(0, 11);
            presetHolder.Controls.Add(presetBox);
            presetBox.SelectedIndexChanged += (s, e) =>
            {
                if (loading) return;
                var o = presetBox.SelectedItem as Option;
                if (o != null && o.Value != "custom") ApplyPreset(o.Value);
            };
            status = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Dim, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(16, 0, 0, 0) };
            bottom.Controls.Add(status);
            bottom.Controls.Add(presetHolder);
            bottom.Controls.Add(presetLabel);
            bottom.Controls.Add(save);
            bottom.Controls.Add(spacer);
            bottom.Controls.Add(playButton);

            nav.Dock = DockStyle.Left;
            nav.Width = 200;
            nav.BackColor = Theme.Panel;
            nav.Padding = new Padding(0, 10, 0, 0);
            nav.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, nav.Width - 1, 0, nav.Width - 1, nav.Height); };

            nav.Controls.Add(new Label { Text = "Made by fenomp  ·  " + Updater.Current, ForeColor = Theme.Accent, Font = Theme.F(9.5f, FontStyle.Bold), Dock = DockStyle.Bottom, Height = 38, TextAlign = ContentAlignment.MiddleCenter, BackColor = Theme.Panel, Padding = new Padding(0, 0, 1, 0) });

            content.Dock = DockStyle.Fill;
            content.BackColor = Theme.Back;

            Controls.Add(content);
            Controls.Add(nav);
            Controls.Add(bottom);
            Controls.Add(header);
        }

        void AddNav(string name, string icon)
        {
            var b = new NavButton(icon + "   " + name);
            b.Click += (s, e) => ShowPage(name);
            b.Tag = name;
            navButtons.Add(b);
            nav.Controls.Add(b);
            b.BringToFront();
        }

        void ShowPage(string name)
        {
            foreach (var p in pages.Values) p.Visible = false;
            pages[name].Visible = true;
            foreach (var b in navButtons) b.SetSelected((string)b.Tag == name);
            if (name == "Controllers") DetectPads();
        }

        Page NewPage(string name, string icon)
        {
            var p = new Page { Visible = false };
            p.Resize += (s, e) => { foreach (Control c in p.Controls) { c.Width = p.RowWidth; if (c is Label && (c.Tag as string) == "hint") c.Height = HintHeight(c); } };
            pages[name] = p;
            content.Controls.Add(p);
            AddNav(name, icon);
            return p;
        }

        // ---------------------------------------------------------------- building blocks
        ComboBox MakeCombo(Option[] options)
        {
            var c = new DarkCombo();
            c.Items.AddRange(options);
            c.MouseWheel += (s, e) => ((HandledMouseEventArgs)e).Handled = true;
            return c;
        }

        void Section(Page p, string title, string subtitle = null)
        {
            var l = new Label { Text = title.ToUpperInvariant(), ForeColor = Theme.Accent, Font = Theme.F(10f, FontStyle.Bold), AutoSize = false, Height = 34, Width = p.RowWidth, TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 14, 0, 0) };
            p.Controls.Add(l);
            if (subtitle != null) Hint(p, subtitle);
        }

        static int HintHeight(Control c) { return TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width, 0), TextFormatFlags.WordBreak).Height + 6; }

        void Hint(Page p, string text)
        {
            var l = new Label { Text = text, ForeColor = Theme.Dim, Font = Theme.F(9f), AutoSize = false, Width = p.RowWidth, Margin = new Padding(0, 0, 0, 4) };
            l.Tag = "hint";
            l.Height = HintHeight(l);
            p.Controls.Add(l);
        }

        Panel Row(Page p, string label, string help, Control control, int controlWidth = 300)
        {
            var row = new Panel { Width = p.RowWidth, Height = help == null ? 44 : 58, BackColor = Theme.Back, Margin = new Padding(0, 2, 0, 2) };
            var l = new Label { Text = label, ForeColor = Theme.Text, Font = Theme.F(10.5f), AutoSize = false, Location = new Point(0, 4), Size = new Size(380, 24) };
            row.Controls.Add(l);
            if (help != null)
            {
                var h = new Label { Text = help, ForeColor = Theme.Dim, Font = Theme.F(8.5f), AutoSize = false, Location = new Point(0, 28), Size = new Size(row.Width - controlWidth - 20, 28), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
                row.Controls.Add(h);
                Action fit = () => { h.Height = HintHeight(h); int full = Math.Max(58, 30 + h.Height); if (row.Height != full) row.Height = full; };
                row.SizeChanged += (s, e) => fit();
                fit();
            }
            control.Width = controlWidth;
            control.Location = new Point(row.Width - controlWidth, 6);
            control.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            row.Controls.Add(control);
            row.Paint += (s, e) => { using (var pen = new Pen(Color.FromArgb(34, 44, 36))) e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1); };
            p.Controls.Add(row);
            return row;
        }

        Panel Combo(Page p, string key, string label, string help, params Option[] options)
        {
            var c = MakeCombo(options);
            c.SelectedIndexChanged += (s, e) => { var o = c.SelectedItem as Option; if (o != null && !loading) { S[key] = o.Value; Changed(key); } };
            refreshers.Add(() =>
            {
                int idx = Array.FindIndex(options, o => o.Value == S[key]);
                c.SelectedIndex = idx >= 0 ? idx : 0;
            });
            return Row(p, label, help, c);
        }

        void Slider(Page p, string key, string label, string help, int min, int max, string suffix, int step = 1, Func<int, string> format = null)
        {
            var holder = new Panel { Height = 32, BackColor = Theme.Back };
            var bar = new TrackBar { Minimum = min, Maximum = max, TickStyle = TickStyle.None, SmallChange = step, LargeChange = step * 5, AutoSize = false, Height = 30, BackColor = Theme.Back };
            var val = new Label { ForeColor = Theme.Accent, Font = Theme.F(10f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Right, Width = 78 };
            bar.Dock = DockStyle.Fill;
            bar.MouseWheel += (s, e) => ((HandledMouseEventArgs)e).Handled = true;
            holder.Controls.Add(bar);
            holder.Controls.Add(val);
            Func<int, string> fmt = format ?? (v => v + suffix);
            bar.ValueChanged += (s, e) =>
            {
                int v = bar.Value / step * step;
                val.Text = fmt(v);
                if (!loading) { S[key] = v.ToString(); Changed(key); }
            };
            refreshers.Add(() => { int v = Math.Max(min, Math.Min(max, S.Int(key))); bar.Value = v; val.Text = fmt(v); });
            Row(p, label, help, holder, 340);
        }

        void Check(Page p, string key, string label, string help)
        {
            var c = new CheckBox { Text = "", AutoSize = false, Height = 26, Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(9.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            c.FlatAppearance.BorderColor = Theme.Line;
            c.FlatAppearance.CheckedBackColor = Theme.Green;
            c.FlatAppearance.MouseOverBackColor = Theme.Line;
            Action paint = () =>
            {
                c.Text = c.Checked ? "ON" : "OFF";
                c.BackColor = c.Checked ? Theme.Green : Theme.Card;
                c.ForeColor = c.Checked ? Color.White : Theme.Dim;
            };
            c.CheckedChanged += (s, e) => { paint(); if (!loading) { S[key] = c.Checked ? "1" : "0"; Changed(key); } };
            refreshers.Add(() => { c.Checked = S.On(key); paint(); });
            Row(p, label, help, c, 120);
        }

        void Buttons(Page p, params KeyValuePair<string, Action>[] buttons)
        {
            var flow = new FlowLayoutPanel { Width = p.RowWidth, Height = 44, BackColor = Theme.Back, Margin = new Padding(0, 6, 0, 6) };
            foreach (var b in buttons)
            {
                var btn = new FlatButton(b.Key) { AutoSize = true, Padding = new Padding(10, 0, 10, 0), Margin = new Padding(0, 0, 10, 0) };
                var act = b.Value;
                btn.Click += (s, e) => act();
                flow.Controls.Add(btn);
            }
            p.Controls.Add(flow);
        }

        static KeyValuePair<string, Action> B(string text, Action a) { return new KeyValuePair<string, Action>(text, a); }

        void Changed(string key)
        {
            if (S["preset"] != "custom" && PresetValues("balanced").ContainsKey(key))
            {
                S["preset"] = "custom";
                loading = true;
                presetBox.SelectedIndex = presetBox.Items.Count - 1;
                loading = false;
            }
            UpdateSummary();
        }

        void RefreshAll()
        {
            loading = true;
            foreach (var r in refreshers) r();
            for (int i = 0; i < presetBox.Items.Count; ++i)
                if (((Option)presetBox.Items[i]).Value == S["preset"]) presetBox.SelectedIndex = i;
            if (presetBox.SelectedIndex < 0) presetBox.SelectedIndex = presetBox.Items.Count - 1;
            loading = false;
            UpdateSummary();
        }

        void SetStatus(string text) { status.Text = text; }

        // ---------------------------------------------------------------- pages
        Panel summary;

        void BuildPages()
        {
            var play = NewPage("Play", "▶");
            {
                BuildUpdateCard(play);
                setupBox = new Panel { Width = play.RowWidth, Height = 250, BackColor = Theme.Card, Margin = new Padding(0, 14, 0, 6) };
                setupTitle = new Label { Text = "Choose your Jumanji disc image", Font = Theme.F(16f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = false, Location = new Point(22, 18), Size = new Size(700, 34) };
                setupText = new Label { ForeColor = Theme.Dim, Font = Theme.F(10f), AutoSize = false, Location = new Point(24, 56), Size = new Size(setupBox.Width - 48, 84), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
                setupBar = new Panel { Location = new Point(24, 148), Size = new Size(setupBox.Width - 48, 14), BackColor = Theme.Line, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right, Visible = false };
                setupBar.Paint += (s, e) => { using (var b = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(b, 0, 0, setupBar.Width * setupDone / 100, setupBar.Height); };
                setupBar.Resize += (s, e) => setupBar.Invalidate();
                setupButton = new FlatButton("Choose file...", true) { Width = 220, Location = new Point(24, 182) };
                setupButton.Click += (s, e) => { if (setup == null) ChooseDisc(); else { setupButton.Enabled = false; setup.Cancel(); } };
                setupBox.Controls.AddRange(new Control[] { setupTitle, setupText, setupBar, setupButton });
                play.Controls.Add(setupBox);
                readyTitle = new Label { Text = "READY TO PLAY", ForeColor = Theme.Accent, Font = Theme.F(10f, FontStyle.Bold), AutoSize = false, Height = 34, Width = play.RowWidth, TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 14, 0, 0) };
                play.Controls.Add(readyTitle);
                summary = new Panel { Width = play.RowWidth, Height = 178, BackColor = Theme.Card, Margin = new Padding(0, 6, 0, 6) };
                summary.Paint += PaintSummary;
                summary.Resize += (s, e) => summary.Invalidate();
                play.Controls.Add(summary);
                Hint(play, "Pick a preset below or fine-tune everything on the pages to the left. Options are read when the game starts. " +
                           "In game: F1 opens the menu (settings, keys, saves), F2 changes the picture style, F5 / F8 quick save / load, F11 full screen. Settings changed in the game are kept here too.");
                Section(play, "Shortcuts");
                var shortcuts = new List<KeyValuePair<string, Action>> { B("Saves folder", () => OpenFolder(Paths.Data)), B("Last game log", () => OpenFile(Paths.Log)) };
                if (Paths.Release) shortcuts.Add(B("Set up again", () => { if (setup == null && Paths.Ready && MessageBox.Show(this, "Prepare the game again from a disc image? Your saves and options stay.", "Jumanji", MessageBoxButtons.OKCancel) == DialogResult.OK) ChooseDisc(); }));
                shortcuts.Add(B("Reset all options", () => { if (MessageBox.Show(this, "Put every option back to its default?", "Jumanji", MessageBoxButtons.OKCancel) != DialogResult.OK) return; foreach (var kv in Settings.Defaults) S[kv.Key] = kv.Value; ApplyPreset("balanced"); }));
                Buttons(play, shortcuts.ToArray());
                UpdateReady();
            }

            var display = NewPage("Display", "▣");
            {
                Section(display, "Window");
                Combo(display, "display", "Screen mode", "F11 switches while playing.",
                    new Option("window", "Window"), new Option("fullscreen", "Full screen"));
                Combo(display, "aspect", "Aspect ratio", "The game has no widescreen mode of its own: 16:9 stretches the 4:3 picture.",
                    new Option("auto", "Automatic"), new Option("4:3", "4:3 (original)"), new Option("16:9", "16:9 (stretched)"), new Option("stretch", "Fill the window"));
                Combo(display, "overscan", "Crop edges (overscan)", "Cuts the borders that old TVs used to hide.",
                    new Option("0", "Off"), new Option("1", "3 %"), new Option("2", "5 %"), new Option("3", "7 %"), new Option("4", "10 %"));
                Check(display, "fps_counter", "FPS counter", "Shows the game's frame rate in the corner.");
                Section(display, "Presentation");
                Combo(display, "vsync", "Vertical sync", "Triple buffering has no tearing and little input lag.",
                    new Option("mailbox", "Triple buffering (recommended)"), new Option("fifo", "VSync on"), new Option("relaxed", "Adaptive VSync"), new Option("immediate", "Off (may tear)"));
                Combo(display, "latency", "Frames queued on the GPU", "The lowest lag costs no speed in the tests; more can even out a PC that stutters.",
                    new Option("0", "1  (lowest input lag)"), new Option("2", "2"), new Option("3", "3"));
                Combo(display, "backend", "Graphics API", null,
                    new Option("auto", "Automatic"), new Option("dx12", "Direct3D 12"), new Option("vulkan", "Vulkan"));
                Combo(display, "gpu", "Graphics card", "For laptops with two graphics cards.",
                    new Option("high", "High performance"), new Option("low", "Power saving"));
            }

            var gfx = NewPage("Graphics", "✦");
            {
                Section(gfx, "Resolution and upscaling", "The game is drawn at part of your screen's resolution and the upscaler makes the rest, on any graphics card. The game draws in whole steps of the PS2's 640 x 512, so on some screens two modes give the same. (DLSS needs motion data that PS2 games do not have.)");
                Combo(gfx, "quality", "Upscaling mode", "The heaviest option for the graphics card. Automatic is Quality with a dedicated graphics card and the PS2's resolution without one.",
                    Qualities);
                Combo(gfx, "scale", "Internal resolution", "Only used when the mode is Custom. 2x draws four times the pixels.",
                    new Option("1", "1x  (PS2 original)"), new Option("2", "2x  (strong GPU)"), new Option("3", "3x  (strong GPU)"), new Option("4", "4x  (very strong GPU)"));
                Combo(gfx, "upscaler", "Upscaler", "How the picture is enlarged to the window.",
                    new Option("fsr", "FSR 1 (edge-adaptive, recommended)"), new Option("lanczos", "Lanczos-3"), new Option("bicubic", "Bicubic"),
                    new Option("bilinear", "Bilinear (soft)"), new Option("nearest", "Nearest (hard pixels)"), new Option("auto", "Automatic (F2 style)"));
                Combo(gfx, "look", "F2 style", "Only used when the upscaler is Automatic.",
                    new Option("sharp_edges", "Sharp + smooth edges"), new Option("sharp", "Sharp"), new Option("crisp", "Crisp pixels"), new Option("crisp_edges", "Crisp + smooth edges"),
                    new Option("soft", "Soft (TV)"), new Option("soft_edges", "Soft + smooth edges"));
                Section(gfx, "Anti-aliasing and sharpness");
                Combo(gfx, "aa", "Anti-aliasing", "Supersampling (SSAA) is one of the upscaling modes above.",
                    new Option("fxaa", "FXAA"), new Option("off", "Off"));
                Slider(gfx, "sharpen", "Sharpening", "Contrast-adaptive, like AMD CAS.", 0, 100, " %");
                Combo(gfx, "sharp2d", "2D text and menus", "How text and icons are enlarged above 1x internal resolution.",
                    new Option("0", "Soft"), new Option("1", "Sharp"), new Option("2", "Sharpest"));
                Check(gfx, "mipmaps", "Mipmaps", "Less shimmering on distant textures.");
                Check(gfx, "deinterlace", "Deinterlace", "Blends the two interlaced fields into a steady picture.");
                Section(gfx, "Screen filter");
                Combo(gfx, "filter", "Filter", "CRT adds curvature, an RGB mask and a vignette.",
                    new Option("none", "None"), new Option("scanlines", "Scanlines"), new Option("crt", "CRT"));
                Slider(gfx, "scanlines", "Scanline strength", null, 0, 100, " %");
                Section(gfx, "Colour");
                Slider(gfx, "gamma", "Gamma", null, 50, 300, "", 5, v => (v / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                Slider(gfx, "brightness", "Brightness", null, -100, 100, "");
                Slider(gfx, "contrast", "Contrast", null, 0, 200, " %");
                Slider(gfx, "saturation", "Saturation", null, 0, 200, " %");
            }

            var perf = NewPage("Performance", "⚡");
            {
                Section(perf, "Frame rate", "Real frames, not interpolated: the game draws that many pictures a second and keeps its normal speed. The PS2 showed 50 (25 in some minigames).");
                Combo(perf, "fps", "Frame rate", "Match the screen picks your monitor's rate, up to 240. Each step up needs that much more processor and graphics power.",
                    new Option("auto", "Match the screen"), new Option("50", "50 fps  (PS2)"), new Option("60", "60 fps"), new Option("75", "75 fps"), new Option("90", "90 fps"), new Option("100", "100 fps"), new Option("120", "120 fps"),
                    new Option("144", "144 fps"), new Option("165", "165 fps"), new Option("180", "180 fps"), new Option("240", "240 fps"));
                Check(perf, "adapt", "Adapt to this PC", "In scenes the PC cannot hold, lowers the frame rate for a while instead of slowing the game down.");
                Check(perf, "every_frame", "Full frame rate in every scene", "Some minigames ran at half rate on the PS2. Off keeps them that way.");
                Section(perf, "Game speed");
                Combo(perf, "speed", "Game speed", "Slow motion or fast forward for the whole game.",
                    new Option("50", "50 %"), new Option("75", "75 %"), new Option("100", "100 %  (normal)"), new Option("125", "125 %"), new Option("150", "150 %"), new Option("200", "200 %"), new Option("300", "300 %"),
                    new Option("unlimited", "No limit (as fast as possible)"));
                Combo(perf, "pace", "Picture pacing", "Holds the game to fewer new pictures per second. Leave on Automatic.",
                    new Option("auto", "Automatic"), new Option("60", "Every refresh"), new Option("30", "Every 2nd refresh"), new Option("20", "Every 3rd refresh"), new Option("15", "Every 4th refresh"));
                Section(perf, "Processor");
                Slider(perf, "ee_speed", "PS2 processor overclock", "Can reduce the game's own slowdowns. Needs a faster PC and may upset the game.", 100, 400, " %", 25);
                Check(perf, "vu_thread", "Vector unit on its own thread", "Faster on processors with several cores.");
            }

            var pads = NewPage("Controllers", "🎮");
            {
                Section(pads, "Connected controllers", "Xbox, PlayStation (DualShock 3/4, DualSense), Switch Pro, Joy-Con, USB adapters for PS2 pads and generic DirectInput pads. One controller per player, up to 4.");
                padList = new TextBox { Multiline = true, ReadOnly = true, BackColor = Theme.Card, ForeColor = Theme.Text, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 9.5f), Width = pads.RowWidth, Height = 92, Margin = new Padding(0, 4, 0, 4) };
                pads.Controls.Add(padList);
                Buttons(pads, B("Detect controllers", DetectPads), B("Update controller database", UpdateControllerDb), B("Windows controller test", () => Shell("joy.cpl")));
                Section(pads, "Players");
                Check(pads, "multitap", "Multitap (4 players)", "Off leaves the console's two controller ports.");
                Combo(pads, "layout", "Button layout", "Nintendo swaps A/B and X/Y.",
                    new Option("xbox", "Standard (by position)"), new Option("nintendo", "Nintendo (A/B and X/Y swapped)"));
                Check(pads, "generic", "Accept unknown controllers", "Controllers without a known profile get the most common DirectInput layout.");
                Check(pads, "background", "Controllers work in the background", "Keeps controllers working while another window is in front.");
                Section(pads, "Sticks and rumble");
                Slider(pads, "deadzone", "Stick dead zone", "Ignores small drift from worn sticks.", 0, 50, " %");
                Slider(pads, "trigger", "Trigger threshold (L2 / R2)", null, 1, 90, " %");
                Slider(pads, "rumble", "Rumble strength", "0 turns rumble off.", 0, 200, " %", 10);
                Section(pads, "Keyboard and mouse", "Double-click a cell to change it. Separate several keys with commas and use English names: Space, Enter, Left Shift, A, Up, Left Mouse...");
                keyGrid = new DataGridView
                {
                    Width = pads.RowWidth, Height = 330, BackgroundColor = Theme.Card, BorderStyle = BorderStyle.None, GridColor = Theme.Line,
                    AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EnableHeadersVisualStyles = false, ColumnHeadersHeight = 30, Margin = new Padding(0, 4, 0, 4)
                };
                keyGrid.DefaultCellStyle.BackColor = Theme.Card;
                keyGrid.DefaultCellStyle.ForeColor = Theme.Text;
                keyGrid.DefaultCellStyle.SelectionBackColor = Theme.Line;
                keyGrid.DefaultCellStyle.SelectionForeColor = Theme.Accent;
                keyGrid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
                keyGrid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Accent;
                keyGrid.Columns.Add("action", "Button / option");
                keyGrid.Columns.Add("keys", "Keys");
                keyGrid.Columns[0].ReadOnly = true;
                keyGrid.Columns[0].FillWeight = 35;
                foreach (DataGridViewColumn c in keyGrid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
                pads.Controls.Add(keyGrid);
                Buttons(pads, B("Save keys", SaveKeys), B("Reload", LoadKeys), B("Default keys", ResetKeys), B("Open keys.ini", () => OpenFile(KeysPath())));
                LoadKeys();
            }

            var audio = NewPage("Audio", "♪");
            {
                Section(audio, "Sound");
                Slider(audio, "volume", "Volume", null, 0, 200, " %", 5);
                Check(audio, "stretch", "Stretch sound when the game slows down", "Avoids gaps and crackling when the PC cannot keep up. The pitch stays the same.");
                Check(audio, "reverb", "Reverb", "The echo effect of the PS2 sound chip.");
            }

            var tex = NewPage("HD Textures", "▦");
            {
                Section(tex, "Texture packs", "Dump the game's textures as PNG files, edit or enlarge them (2x, 4x or 8x), and the game loads them in place of the originals.");
                Check(tex, "tex_dump", "Dump textures while playing", "Saves each new texture to textures\\dump.");
                Check(tex, "tex_hd", "Use HD textures", "Loads the changed PNG files from textures\\hd.");
                Check(tex, "tex_reload", "Live reload", "Shows changes without restarting the game.");
                Buttons(tex, B("Open dumped textures", () => OpenFolder(TexDir("dump"))), B("Open HD textures", () => OpenFolder(TexDir("hd"))),
                    B("Copy dumped to HD", CopyDumpToHd));
            }

            var system = NewPage("System", "⚙");
            {
                Section(system, "Console");
                Combo(system, "language", "Game language", "The language the console is set to.",
                    new Option("en", "English"), new Option("fr", "French"), new Option("de", "German"), new Option("es", "Spanish"), new Option("it", "Italian"), new Option("nl", "Dutch"));
                Section(system, "Advanced", "Extra environment variables for the runtime, one per line (NAME=value). These win over the options above.");
                var extra = new TextBox { Multiline = true, BackColor = Theme.Card, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 10f), Width = system.RowWidth, Height = 110, ScrollBars = ScrollBars.Vertical };
                extra.TextChanged += (s, e) => { if (!loading) S["extra_env"] = extra.Text.Replace("\r", ""); };
                refreshers.Add(() => extra.Text = S["extra_env"].Replace("\n", "\r\n"));
                system.Controls.Add(extra);
                Buttons(system, B("Logs folder", () => OpenFolder(Path.Combine(Paths.Data, "logs"))), B("Launcher folder", () => OpenFolder(root)));
                BuildUpdateSection(system);
                Section(system, "Credits", "Jumanji Recomp, made by fenomp. Built with ps2-native-recomp (Samir Nuri and exoteric33, MIT licence). A fan project: Jumanji and the original game belong to their owners.");
            }

        }

        // ---------------------------------------------------------------- presets
        static Dictionary<string, string> PresetValues(string name)
        {
            // every preset sets the same options, so going from one to another leaves nothing behind
            var p = new Dictionary<string, string> { {"quality", "auto"}, {"upscaler", "fsr"}, {"look", "sharp_edges"}, {"aa", "fxaa"}, {"sharpen", "25"}, {"sharp2d", "1"},
                                                     {"filter", "none"}, {"scanlines", "35"}, {"aspect", "auto"} };
            switch (name)
            {
                case "original": p["quality"] = "custom"; p["scale"] = "1"; p["upscaler"] = "nearest"; p["aa"] = "off"; p["sharpen"] = "0"; p["aspect"] = "4:3"; break;
                case "quality": p["quality"] = "native"; p["sharpen"] = "20"; p["sharp2d"] = "2"; break;
                case "performance": p["quality"] = "ultra_performance"; p["aa"] = "off"; break;
                case "crt": p["quality"] = "custom"; p["scale"] = "1"; p["upscaler"] = "bilinear"; p["aa"] = "off"; p["sharpen"] = "0"; p["filter"] = "crt"; p["scanlines"] = "45"; p["aspect"] = "4:3"; break;
            }
            return p;
        }

        void ApplyPreset(string name)
        {
            foreach (var kv in PresetValues(name)) S[kv.Key] = kv.Value;
            S["preset"] = name;
            RefreshAll();
            SetStatus("Preset applied: " + ((Option)presetBox.SelectedItem).Label);
        }

        void UpdateSummary() { if (summary != null) summary.Invalidate(); }

        void PaintSummary(object sender, PaintEventArgs e)
        {
            var rows = new[]
            {
                new[] { "Picture", QualityName() + UpscalerName() + ", " + (S["aa"] == "fxaa" ? "FXAA" : "no anti-aliasing") + (S.Int("sharpen") > 0 ? ", sharpening " + S["sharpen"] + " %" : "") },
                new[] { "Display", (S["display"] == "fullscreen" ? "Full screen" : "Window") + ", aspect " + S["aspect"] + (S["filter"] == "none" ? "" : ", " + (S["filter"] == "crt" ? "CRT" : "scanlines") + " filter") },
                new[] { "Frame rate", Fps() + " fps" + (S.On("adapt") ? ", adapts to this PC" : "") + (S["speed"] == "100" ? "" : S["speed"] == "unlimited" ? ", no speed limit" : ", game speed " + S["speed"] + " %") + (S.Int("ee_speed") > 100 ? ", overclock " + S["ee_speed"] + " %" : "") },
                new[] { "Controllers", (S.On("multitap") ? "Up to 4 players" : "Up to 2 players") + ", dead zone " + S["deadzone"] + " %, rumble " + S["rumble"] + " %" },
                new[] { "Volume", S["volume"] + " %" }
            };
            using (var f = Theme.F(10.5f))
                for (int i = 0; i < rows.Length; ++i)
                {
                    int y = 16 + i * 27;
                    TextRenderer.DrawText(e.Graphics, rows[i][0], f, new Point(18, y), Theme.Dim);
                    TextRenderer.DrawText(e.Graphics, rows[i][1], f, new Rectangle(140, y, summary.Width - 150, 24), Theme.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
        }

        // ---------------------------------------------------------------- upscaling modes and the screen
        static readonly Option[] Qualities =
        {
            new Option("auto", "Automatic (recommended)"), new Option("off", "Off  (PS2 picture, plain enlargement)"), new Option("ultra_performance", "Ultra Performance  (1/3 of the screen)"),
            new Option("performance", "Performance  (1/2)"), new Option("balanced", "Balanced  (1/1.7)"), new Option("quality", "Quality  (1/1.5)"), new Option("ultra_quality", "Ultra Quality  (1/1.3)"),
            new Option("native", "Native resolution  (no upscaling)"), new Option("supersampling", "Supersampling, SSAA  (2 times the screen)"), new Option("custom", "Custom  (internal resolution below)")
        };

        // No graphics card of its own: AMD and Intel graphics inside the processor. Their names say it.
        static bool? weak;
        static bool WeakGraphics()
        {
            if (weak == null)
            {
                bool own = false;
                for (uint i = 0; i < 32; ++i)
                {
                    var d = new Native.DISPLAY_DEVICEW { cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICEW)) };
                    if (!Native.EnumDisplayDevicesW(null, i, ref d, 0)) break;
                    if (System.Text.RegularExpressions.Regex.IsMatch(d.DeviceString ?? "", @"NVIDIA|GeForce|Quadro|Radeon (\(TM\) )?(RX|Pro|R9|VII)|Arc(\(TM\))? [AB]\d", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) own = true;
                }
                weak = !own;
            }
            return weak.Value;
        }

        // the same numbers as quality_scale in host/window.cpp; for a window, the height it opens with
        int DrawnScale(out int lines)
        {
            lines = S["display"] == "fullscreen" ? Screen.PrimaryScreen.Bounds.Height : 720;
            var q = S["quality"];
            if (q == "auto") { if (WeakGraphics() || S["gpu"] == "low") return 1; q = "quality"; }
            double x = lines / 512.0;
            int scale = 1;
            switch (q)
            {
                case "ultra_performance": scale = (int)Math.Round(x / 3.0, MidpointRounding.AwayFromZero); break;
                case "performance": scale = (int)Math.Round(x / 2.0, MidpointRounding.AwayFromZero); break;
                case "balanced": scale = (int)Math.Round(x / 1.7, MidpointRounding.AwayFromZero); break;
                case "quality": scale = (int)Math.Ceiling(x / 1.5 - 0.25); break;
                case "ultra_quality": scale = (int)Math.Ceiling(x / 1.3 - 0.25); break;
                case "native": scale = (int)Math.Ceiling(x - 0.25); break;
                case "supersampling": scale = (int)Math.Ceiling(x * 2.0 - 0.25); break;
                case "custom": scale = S.Int("scale"); break;
            }
            return Math.Max(1, Math.Min(4, scale));
        }

        string QualityName()
        {
            int lines, scale = DrawnScale(out lines);
            var o = Qualities.FirstOrDefault(x => x.Value == S["quality"]);
            var name = o == null ? "Custom" : o.Label.Split('(')[0].Trim();
            return name + ": " + 640 * scale + " x " + 512 * scale + " drawn, " + lines + " lines shown, ";
        }

        static readonly int[] Rates = { 60, 75, 90, 100, 120, 144, 165, 180, 240 };
        int Fps()
        {
            if (S["fps"] != "auto") return Math.Max(50, Math.Min(240, S.Int("fps")));
            var m = new Native.DEVMODEW { dmSize = (ushort)Marshal.SizeOf(typeof(Native.DEVMODEW)) };
            int hz = Native.EnumDisplaySettingsW(Screen.PrimaryScreen.DeviceName, -1, ref m) && m.dmDisplayFrequency > 1 ? (int)m.dmDisplayFrequency : 60;
            int best = 50;
            foreach (var r in Rates) if (r <= hz + 1) best = r;
            return best;
        }

        string UpscalerName()
        {
            if (S["quality"] == "off") return "bilinear";
            switch (S["upscaler"])
            {
                case "fsr": return "FSR 1";
                case "lanczos": return "Lanczos-3";
                case "bicubic": return "bicubic";
                case "bilinear": return "bilinear";
                case "nearest": return "nearest";
                default: return "F2 style";
            }
        }

        // ---------------------------------------------------------------- controllers
        void DetectPads()
        {
            if (padList == null) return;
            var lines = new List<string>();
            for (int i = 0; i < 4; ++i)
            {
                Native.XINPUT_STATE st;
                try { if (Native.XInputGetState(i, out st) == 0) lines.Add("XInput " + (i + 1) + ":  Xbox / XInput controller"); }
                catch { break; }
            }
            int n = 0;
            try { n = Native.joyGetNumDevs(); } catch { }
            for (int i = 0; i < n && i < 16; ++i)
            {
                var info = new Native.JOYINFO();
                if (Native.joyGetPos(i, ref info) != 0) continue;
                var caps = new Native.JOYCAPSW();
                if (Native.joyGetDevCapsW((IntPtr)i, ref caps, Marshal.SizeOf(typeof(Native.JOYCAPSW))) == 0)
                    lines.Add("Controller " + (i + 1) + ":  " + caps.szPname + "  (" + caps.wNumButtons + " buttons, " + caps.wNumAxes + " axes)");
            }
            padList.Text = lines.Count == 0 ? "No controller found. Connect one by USB or Bluetooth, then click Detect controllers.\r\nThe keyboard and mouse always work as player 1."
                                            : string.Join("\r\n", lines.Distinct().ToArray());
        }

        void UpdateControllerDb()
        {
            const string url = "https://raw.githubusercontent.com/mdqinc/SDL_GameControllerDB/master/gamecontrollerdb.txt";
            var target = Path.Combine(Path.GetDirectoryName(Paths.Exe), "gamecontrollerdb.txt");
            if (MessageBox.Show(this, "Download the community controller database (SDL_GameControllerDB) from\n" + url +
                                     "\nand place it next to the game? It helps less common controllers get the right buttons.", "Controller database",
                                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                using (var wc = new WebClient()) wc.DownloadFile(url, target);
                SetStatus("Controller database updated (" + new FileInfo(target).Length / 1024 + " KB).");
            }
            catch (Exception ex) { MessageBox.Show(this, "Download failed: " + ex.Message, "Error"); }
        }

        string KeysPath() { return Path.Combine(Paths.Data, "keys.ini"); }

        static readonly Dictionary<string, string> KeyNames = new Dictionary<string, string>
        {
            {"dpad_up", "D-pad up"}, {"dpad_down", "D-pad down"}, {"dpad_left", "D-pad left"}, {"dpad_right", "D-pad right"},
            {"left_up", "Left stick up"}, {"left_down", "Left stick down"}, {"left_left", "Left stick left"}, {"left_right", "Left stick right"},
            {"right_up", "Right stick up"}, {"right_down", "Right stick down"}, {"right_left", "Right stick left"}, {"right_right", "Right stick right"},
            {"cross", "✕ Cross"}, {"circle", "○ Circle"}, {"square", "□ Square"}, {"triangle", "△ Triangle"},
            {"l1", "L1"}, {"r1", "R1"}, {"l2", "L2"}, {"r2", "R2"}, {"l3", "L3"}, {"r3", "R3"}, {"start", "Start"}, {"select", "Select"},
            {"mouse_stick", "Mouse as stick (off / left / right)"}, {"mouse_speed", "Mouse speed"}, {"mouse_invert", "Invert mouse (off / x / y / both)"}, {"mouse_deadzone", "Mouse dead zone (%)"}
        };

        void LoadKeys()
        {
            keyGrid.Rows.Clear();
            var path = KeysPath();
            if (!File.Exists(path)) { keyGrid.Rows.Add("(keys.ini does not exist yet: the game creates it on its first start)", ""); return; }
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var name = line.Substring(0, eq).Trim();
                if (name == "look" || name == "scale" || name == "sharp_2d" || name == "pace" || name == "widescreen") continue;
                string label;
                int r = keyGrid.Rows.Add(KeyNames.TryGetValue(name, out label) ? label : name, line.Substring(eq + 1).Trim());
                keyGrid.Rows[r].Tag = name;
            }
        }

        void SaveKeys()
        {
            var path = KeysPath();
            if (!File.Exists(path)) return;
            var values = new Dictionary<string, string>();
            foreach (DataGridViewRow r in keyGrid.Rows)
                if (r.Tag != null) values[(string)r.Tag] = Convert.ToString(r.Cells[1].Value ?? "").Trim();
            var lines = File.ReadAllLines(path).ToList();
            for (int i = 0; i < lines.Count; ++i)
            {
                var t = lines[i].Trim();
                if (t.StartsWith("#")) continue;
                int eq = t.IndexOf('=');
                if (eq <= 0) continue;
                var name = t.Substring(0, eq).Trim();
                string v;
                if (values.TryGetValue(name, out v)) lines[i] = name.PadRight(11) + " = " + (v.Length == 0 ? "none" : v);
            }
            File.WriteAllLines(path, lines.ToArray());
            SetStatus("Keys saved to keys.ini");
        }

        void ResetKeys()
        {
            if (MessageBox.Show(this, "Go back to the default keys? The current keys.ini is kept as keys.ini.bak and a new one is created the next time the game starts.", "Default keys", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            var path = KeysPath();
            if (File.Exists(path)) { File.Copy(path, path + ".bak", true); File.Delete(path); }
            LoadKeys();
            SetStatus("keys.ini kept as keys.ini.bak; the default keys return the next time the game starts.");
        }

        // ---------------------------------------------------------------- textures
        string TexDir(string kind)
        {
            var d = Path.Combine(root, @"textures\" + kind);
            Directory.CreateDirectory(d);
            return d;
        }

        void CopyDumpToHd()
        {
            var src = TexDir("dump");
            var dst = TexDir("hd");
            int n = 0;
            foreach (var f in Directory.GetFiles(src))
            {
                var t = Path.Combine(dst, Path.GetFileName(f));
                if (!File.Exists(t) || Path.GetFileName(f) == "textures_index.tsv") { File.Copy(f, t, true); ++n; }
            }
            SetStatus(n + " files copied to textures\\hd. Edit the PNG files there (2x, 4x or 8x size is fine).");
        }

        // ---------------------------------------------------------------- launch
        static readonly string[] Languages = { "en", "fr", "de", "es", "it", "nl" };
        static string LanguageNumber(string language) { return Array.IndexOf(new[] { "ja", "en", "fr", "es", "de", "it", "nl", "pt" }, language).ToString(); }

        Dictionary<string, string> BuildEnv()
        {
            var e = new Dictionary<string, string>();
            e["PS2_WINDOW_TITLE"] = "Jumanji";
            int lines;
            e["PS2_UPSCALE_QUALITY"] = S["quality"];
            e["PS2_GPU_WEAK"] = WeakGraphics() || S["gpu"] == "low" ? "1" : "0";
            e["PS2_SCALE"] = DrawnScale(out lines).ToString();
            e["PS2_UPSCALER"] = S["quality"] == "off" ? "bilinear" : S["upscaler"];
            e["PS2_LOOK"] = S["look"];
            e["PS2_AA"] = S["aa"];
            e["PS2_SHARPEN"] = S["sharpen"];
            e["PS2_SHARP_2D"] = S["sharp2d"];
            e["PS2_FILTER"] = S["filter"];
            e["PS2_SCANLINES"] = S["scanlines"];
            e["PS2_GAMMA"] = S["gamma"];
            e["PS2_BRIGHTNESS"] = S["brightness"];
            e["PS2_CONTRAST"] = S["contrast"];
            e["PS2_SATURATION"] = S["saturation"];
            e["PS2_ASPECT"] = S["aspect"];
            e["PS2_OVERSCAN"] = S["overscan"];
            e["PS2_FPS_COUNTER"] = S["fps_counter"];
            e["PS2_LAUNCHER_INI"] = settingsPath;
            e["PS2_PRESENT_MODE"] = S["vsync"];
            e["PS2_FRAME_LATENCY"] = S["latency"] == "2" || S["latency"] == "3" ? S["latency"] : "1";
            if (S["backend"] != "auto") e["PS2_GPU_BACKEND"] = S["backend"];
            if (S["gpu"] == "low") e["PS2_GPU_LOW_POWER"] = "1";
            if (!S.On("deinterlace")) e["PS2_NO_DEINTERLACE"] = "1";
            if (!S.On("mipmaps")) e["PS2_MIPMAP"] = "0";
            e["PS2_FPS"] = S["fps"];
            e["PS2_FIELD_HZ"] = Fps().ToString();
            e["PS2_ADAPT_HZ"] = S.On("adapt") ? "1" : "0";
            e["PS2_EVERY_REFRESH"] = S.On("every_frame") ? "1" : "0";
            if (S["speed"] == "unlimited") e["PS2_NO_LIMIT"] = "1"; else e["PS2_SPEED"] = S["speed"];
            if (S["pace"] != "auto") e["PS2_PACE"] = S["pace"];
            if (S.Int("ee_speed") > 100) e["PS2_EE_SPEED"] = S["ee_speed"];
            if (!S.On("vu_thread")) e["PS2_NO_VU_THREAD"] = "1";
            e["PS2_MULTITAP"] = S.On("multitap") ? "1" : "0";
            e["PS2_DEADZONE"] = S["deadzone"];
            e["PS2_TRIGGER_THRESHOLD"] = S["trigger"];
            e["PS2_RUMBLE"] = S["rumble"];
            e["PS2_PAD_LAYOUT"] = S["layout"];
            e["PS2_PAD_GENERIC"] = S.On("generic") ? "1" : "0";
            if (S.On("background")) e["PS2_PAD_BACKGROUND"] = "1";
            e["PS2_VOLUME"] = S["volume"];
            if (!S.On("stretch")) e["PS2_AUDIO_STRETCH"] = "0";
            if (!S.On("reverb")) e["PS2_SPU2_REVERB"] = "0";
            if (S.On("tex_dump")) e["PS2_TEX_DUMP"] = TexDir("dump");
            if (S.On("tex_hd")) e["PS2_TEX_OVERRIDES"] = TexDir("hd");
            if (S.On("tex_reload")) e["PS2_TEX_HOT_RELOAD"] = "1";
            e["PS2_LANGUAGE"] = LanguageNumber(S["language"]);
            foreach (var raw in S["extra_env"].Split('\n'))
            {
                var line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq > 0) e[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return e;
        }

        void Launch()
        {
            S.Save();
            if (running != null && !running.HasExited)
            {
                if (MessageBox.Show(this, "The game is already running. Close it and start again with the new options? Unsaved progress is lost.", "Jumanji", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                try { running.Kill(); running.WaitForExit(3000); } catch { }
            }
            StartGame(new Dictionary<string, string>(), "jumanji.ps2", S["language"], "", null);
        }

        // The game runs in its own folder, so every name on its command line is short and plain.
        bool StartGame(Dictionary<string, string> more, string card, string language, string arguments, Action<int> closed)
        {
            S.Save();
            var psi = new ProcessStartInfo(Paths.Exe)
            {
                WorkingDirectory = Paths.Data,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            psi.Arguments = "--disc disc.iso " + (S["display"] == "fullscreen" ? "--fullscreen" : "--window") + " --game-dir . --memcard " + card + " --language " + language + arguments;
            foreach (var kv in BuildEnv()) psi.EnvironmentVariables[kv.Key] = kv.Value;
            foreach (var kv in more) psi.EnvironmentVariables[kv.Key] = kv.Value;
            var logPath = Paths.Log;
            try
            {
                var log = new StreamWriter(logPath, false, new UTF8Encoding(false)) { AutoFlush = true };
                var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
                var gate = new object();
                DataReceivedEventHandler write = (s, a) => { if (a.Data != null) lock (gate) log.WriteLine(a.Data); };
                p.OutputDataReceived += write;
                p.ErrorDataReceived += write;
                p.Exited += (s, a) =>
                {
                    lock (gate) log.Dispose();
                    int code = 0;
                    try { code = p.ExitCode; } catch { }
                    BeginInvoke((Action)(() => { S.Load(); RefreshAll(); SetStatus(code == 0 ? "The game has closed." : "The game closed with code " + code + " (see the last game log)."); if (closed != null) closed(code); }));
                };
                p.Start();
                p.BeginErrorReadLine();
                p.BeginOutputReadLine();
                running = p;
                SetStatus("Playing");
                return true;
            }
            catch (Exception ex) { MessageBox.Show(this, "Could not start the game: " + ex.Message, "Jumanji"); return false; }
        }

        // ---------------------------------------------------------------- first start
        Panel setupBox, setupBar;
        Label setupTitle, setupText, readyTitle;
        FlatButton setupButton, playButton;
        SetupJob setup;
        int setupDone;
        const string SetupHelp = "Use an image of your own disc: Jumanji (Europe), SLES-54382, as .iso, .bin/.cue or .zip.\r\nChoose the file or drop it on this window. The launcher does the rest, once, in a few minutes.\r\nYour file is only read, never changed.";

        void UpdateReady()
        {
            bool yes = Paths.Ready && setup == null;
            setupBox.Visible = !yes;
            readyTitle.Visible = summary.Visible = yes;
            // (a control that is shown for the first time goes to the end of its page by itself)
            var page = setupBox.Parent;
            page.Controls.SetChildIndex(updateBox, 0);
            page.Controls.SetChildIndex(setupBox, 1);
            page.Controls.SetChildIndex(readyTitle, 2);
            page.Controls.SetChildIndex(summary, 3);
            playButton.Text = yes ? "▶  PLAY" : setup != null ? "Please wait..." : "Set up the game";
            playButton.Enabled = setup == null && !updating;
            if (setup == null)
            {
                setupTitle.Text = "Choose your Jumanji disc image";
                if (setupText.Text.Length == 0) setupText.Text = SetupHelp;
                setupButton.Text = "Choose file...";
                setupButton.Enabled = !updating;
                setupBar.Visible = false;
            }
        }

        void ChooseDisc()
        {
            using (var d = new OpenFileDialog { Title = "Choose your Jumanji disc image", Filter = SetupJob.FileFilter })
                if (d.ShowDialog(this) == DialogResult.OK) BeginSetup(d.FileName);
        }

        public void BeginSetup(string file)
        {
            if (setup != null || updating) return;
            if (!Paths.Release) { SetStatus("This is the project folder: the game is built by its own scripts here."); return; }
            if (running != null && !running.HasExited) { SetStatus("Close the game first."); return; }
            ShowPage("Play");
            var clock = Stopwatch.StartNew();
            setup = new SetupJob(file, (percent, what) => Post(() =>
            {
                if (setup == null) return;
                if (percent >= setupDone) { setupDone = percent; setupText.Text = what + "...\r\n" + percent + " %,  " + clock.Elapsed.ToString(@"m\:ss") + "\r\nYou can leave this open and do something else."; }
                setupBar.Invalidate();
            }));
            setupDone = 0;
            setupTitle.Text = "Preparing the game";
            setupText.Text = "Starting...";
            setupText.ForeColor = Theme.Dim;
            SetStatus("");
            setupButton.Text = "Cancel";
            setupBar.Visible = true;
            UpdateReady();
            var job = setup;
            new Thread(() =>
            {
                string problem = null;
                bool stopped = false;
                try { job.Run(); }
                catch (OperationCanceledException) { stopped = true; }
                catch (Exception e) { problem = e.Message; }
                Post(() =>
                {
                    setup = null;
                    setupText.Text = problem ?? SetupHelp;
                    setupText.ForeColor = problem != null ? Color.FromArgb(240, 140, 110) : Theme.Dim;
                    UpdateReady();
                    UpdateSummary();
                    SetStatus(problem != null ? "Setup did not finish: " + problem.Split('\n')[0] : stopped ? "Setup stopped." : "Ready in " + clock.Elapsed.ToString(@"m\:ss") + ". Press PLAY.");
                    if (problem != null) setupTitle.Text = "That did not work";
                });
            }) { IsBackground = true }.Start();
        }

        // ---------------------------------------------------------------- helpers
        void Post(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { } }
        void OpenFolder(string path) { Directory.CreateDirectory(path); Process.Start("explorer.exe", "\"" + path + "\""); }
        void OpenFile(string path) { if (File.Exists(path)) Process.Start("notepad.exe", "\"" + path + "\""); else SetStatus("Does not exist yet: " + path); }
        void Shell(string what) { try { Process.Start(what); } catch (Exception ex) { SetStatus(ex.Message); } }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Updater.CleanUp();
            try { Native.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var form = new LauncherForm();
            if (args.Length > 0 && File.Exists(args[0])) form.Shown += (s, e) => form.BeginSetup(args[0]);  // a disc image dropped on the .exe
            else form.Shown += (s, e) => form.AfterStart(args.Contains("--updated"));
            form.Shown += (s, e) => SelfTest.Begin(form);
            Application.Run(form);
        }
    }
}
