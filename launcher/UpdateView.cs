// The launcher's side of the updates: the card on the Play page, the section on the System page, and making the game again after an update
// that changed the engine.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace JumanjiLauncher
{
    partial class LauncherForm
    {
        Panel updateBox;
        Label updateTitle, updateText, updateState;
        FlatButton updateYes, updateNotes, updateLater;
        UpdateInfo update;
        bool updating, checking;
        volatile bool stopUpdate;

        void BuildUpdateCard(Page page)
        {
            updateBox = new Panel { Width = page.RowWidth, Height = 136, BackColor = Theme.Card, Margin = new Padding(0, 14, 0, 0), Visible = false };
            updateBox.Paint += (s, e) => { using (var b = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(b, 0, 0, 4, updateBox.Height); };
            updateTitle = new Label { Font = Theme.F(13f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = false, Location = new Point(22, 12), Size = new Size(updateBox.Width - 44, 28), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
            updateText = new Label { Font = Theme.F(9.5f), ForeColor = Theme.Dim, AutoSize = false, Location = new Point(24, 42), Size = new Size(updateBox.Width - 48, 40), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
            updateYes = new FlatButton("Update now", true) { Width = 170, Height = 36, Location = new Point(24, 88), Font = Theme.F(10.5f, FontStyle.Bold) };
            updateNotes = new FlatButton("What's new") { Width = 120, Height = 36, Location = new Point(206, 88) };
            updateLater = new FlatButton("Later") { Width = 90, Height = 36, Location = new Point(338, 88) };
            updateYes.Click += (s, e) => InstallUpdate();
            updateNotes.Click += (s, e) => Shell(Updater.Page + "/releases/latest");
            updateLater.Click += (s, e) => { if (updating) { stopUpdate = true; updateLater.Enabled = false; } else updateBox.Visible = false; };
            updateBox.Controls.AddRange(new Control[] { updateTitle, updateText, updateYes, updateNotes, updateLater });
            page.Controls.Add(updateBox);
        }

        void BuildUpdateSection(Page page)
        {
            Section(page, "Updates", "New versions come from the project's page on GitHub. Your saves and options stay as they are.");
            updateState = new Label { Text = "Version " + Updater.Current, ForeColor = Theme.Text, Font = Theme.F(10f), AutoSize = false, Width = page.RowWidth, Height = 26, Margin = new Padding(0, 4, 0, 4) };
            page.Controls.Add(updateState);
            Check(page, "update_check", "Check when the launcher starts", "Asks GitHub for the newest version number. Nothing is installed without your click.");
            Buttons(page, B("Check for updates", () => CheckForUpdate(true)), B("Project page", () => Shell(Updater.Page)));
        }

        void CheckForUpdate(bool asked)
        {
            if (checking || updating) return;
            checking = true;
            if (asked) updateState.Text = "Version " + Updater.Current + ". Checking...";
            new Thread(() =>
            {
                UpdateInfo found = null;
                string problem = null;
                try { found = Updater.Check(); } catch (Exception e) { problem = e.Message; }
                Post(() =>
                {
                    checking = false;
                    if (problem != null) { updateState.Text = "Version " + Updater.Current + ". Could not check for updates" + (asked ? ": " + problem : "."); return; }
                    if (found == null) { updateState.Text = "Version " + Updater.Current + ". This is the newest version."; return; }
                    update = found;
                    updateState.Text = "Version " + Updater.Current + ". Version " + found.Version + " is available.";
                    ShowUpdate(null);
                    if (asked) ShowPage("Play");
                });
            }) { IsBackground = true }.Start();
        }

        void ShowUpdate(string problem)
        {
            updateTitle.Text = "Version " + update.Version + " is available";
            updateText.Text = problem ?? "You have " + Updater.Current + ". The download is " + (update.Size >> 20) + " MB. Your saves and options stay, and the launcher starts again by itself.";
            updateText.ForeColor = problem != null ? Color.FromArgb(240, 140, 110) : Theme.Dim;
            updateYes.Enabled = updateLater.Enabled = true;
            updateLater.Text = "Later";
            updateBox.Visible = true;
            updateBox.Parent.Controls.SetChildIndex(updateBox, 0);
        }

        void InstallUpdate()
        {
            if (updating || update == null) return;
            if (!Paths.Release) { Shell(Updater.Page + "/releases/latest"); return; }
            if (setup != null) { SetStatus("Wait until the game is ready, then update."); return; }
            if (running != null && !running.HasExited) { SetStatus("Close the game first."); return; }
            S.Save();
            updating = true;
            stopUpdate = false;
            updateTitle.Text = "Updating to " + update.Version;
            updateText.ForeColor = Theme.Dim;
            updateText.Text = "Starting...";
            updateYes.Enabled = playButton.Enabled = setupButton.Enabled = false;
            updateLater.Text = "Cancel";
            var info = update;
            new Thread(() =>
            {
                string problem = null;
                bool stopped = false;
                try { Updater.Install(info, (percent, what) => Post(() => updateText.Text = what + "...  " + percent + " %"), () => stopUpdate); }
                catch (OperationCanceledException) { stopped = true; }
                catch (Exception e) { problem = e.Message; }
                Post(() =>
                {
                    if (problem == null && !stopped)
                    {
                        try { Updater.Restart(); } catch (Exception e) { MessageBox.Show(this, "The update is installed. Please start the launcher again.\n" + e.Message, "Jumanji"); }
                        Close();
                        return;
                    }
                    updating = false;
                    UpdateReady();
                    ShowUpdate(problem);
                });
            }) { IsBackground = true }.Start();
        }

        // The game's program has the engine inside, so a new engine means making it again, from the copy of the disc that is already here.
        static string EngineMark { get { return Path.Combine(Paths.Data, "engine.txt"); } }
        static string ReadMark(string file) { try { return File.ReadAllText(file).Trim(); } catch { return ""; } }

        public void AfterStart(bool updated)
        {
            if (updated) SetStatus("Updated to version " + Updater.Current + ".");
            if (Paths.Release && Paths.Ready && ReadMark(EngineMark) != ReadMark(Path.Combine(Paths.App, "engine.txt")))
            {
                BeginSetup(Paths.Disc);
                setupTitle.Text = "Bringing the game up to date";
            }
            if (S.On("update_check")) CheckForUpdate(false);
        }
    }
}
