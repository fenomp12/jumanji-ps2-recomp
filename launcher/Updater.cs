// Updates from GitHub: asks for the newest release of the project, downloads its zip, checks it and puts the new files in the place of the
// old ones. The player's things (the game folder with the saves, and launcher.ini) are never touched. Nothing is sent but the request itself.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("Jumanji Recomp")]
[assembly: AssemblyProduct("Jumanji Recomp")]
[assembly: AssemblyCompany("fenomp")]
[assembly: AssemblyVersion(JumanjiLauncher.Updater.Current + ".0")]
[assembly: AssemblyFileVersion(JumanjiLauncher.Updater.Current + ".0")]

namespace JumanjiLauncher
{
    class UpdateInfo
    {
        public string Version, Notes, Url, Sha256;
        public long Size;
    }

    static class Updater
    {
        public const string Current = "1.0.1";  // (the one place with the version: make_release.py and publish.py read it from here)
        public const string Repository = "fenomp12/jumanji-ps2-recomp";
        public const string Asset = "JumanjiRecomp.zip";
        public const string Page = "https://github.com/" + Repository;

        static string Root { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); } }
        static string Work { get { return Path.Combine(Root, "update"); } }
        static string Old { get { return Path.Combine(Work, "old"); } }

        // For testing: JUMANJI_UPDATE_TEST names a port of this PC that plays GitHub's part. Never another computer.
        static int TestPort { get { int p; return int.TryParse(Environment.GetEnvironmentVariable("JUMANJI_UPDATE_TEST"), out p) ? p : 0; } }

        static HttpWebRequest Request(string url)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;  // TLS 1.2
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "JumanjiRecomp-Launcher";  // (GitHub wants one)
            r.Timeout = r.ReadWriteTimeout = 20000;
            return r;
        }

        // The newest release if it is newer than this launcher, otherwise null. Throws when GitHub cannot be reached.
        public static UpdateInfo Check()
        {
            int port = TestPort;
            var request = Request(port != 0 ? "http://127.0.0.1:" + port + "/latest" : "https://api.github.com/repos/" + Repository + "/releases/latest");
            request.Accept = "application/vnd.github+json";
            string text;
            try
            {
                using (var answer = request.GetResponse())
                using (var reader = new StreamReader(answer.GetResponseStream())) text = reader.ReadToEnd();
            }
            catch (WebException e)
            {
                var r = e.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.NotFound) return null;  // no release yet
                throw;
            }
            var release = new JavaScriptSerializer { MaxJsonLength = 16 << 20 }.DeserializeObject(text) as Dictionary<string, object>;
            if (release == null) throw new SetupException("GitHub gave an answer that could not be read.");
            Version newest;
            var tag = (Text(release, "tag_name") ?? "").TrimStart('v', 'V');
            if (!Version.TryParse(tag, out newest) || newest <= new Version(Current)) return null;
            object list;
            if (!release.TryGetValue("assets", out list) || !(list is IEnumerable)) return null;
            foreach (var item in (IEnumerable)list)
            {
                var a = item as Dictionary<string, object>;
                if (a == null || Text(a, "name") != Asset || (Text(a, "state") ?? "uploaded") != "uploaded") continue;
                var info = new UpdateInfo { Version = tag, Notes = Text(release, "body") ?? "", Url = Text(a, "browser_download_url") ?? "", Size = Convert.ToInt64(a["size"]) };
                var digest = Text(a, "digest") ?? "";
                if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) info.Sha256 = digest.Substring(7).ToLowerInvariant();
                var from = port != 0 ? "http://127.0.0.1:" + port + "/" : Page + "/releases/download/";
                if (!info.Url.StartsWith(from, StringComparison.OrdinalIgnoreCase)) throw new SetupException("The update is not where it should be, so it was not downloaded.");
                return info;
            }
            return null;  // (the release has no zip yet)
        }

        static string Text(Dictionary<string, object> from, string key) { object v; return from.TryGetValue(key, out v) ? v as string : null; }

        // Downloads, checks and installs. Afterwards the new launcher only has to be started. Any problem leaves the old version as it was.
        public static void Install(UpdateInfo info, Action<int, string> report, Func<bool> cancelled)
        {
            if (info.Sha256 == null) throw new SetupException("GitHub gave no checksum for this file. Please download it from the project page.");
            try
            {
                DeleteFolder(Work);
                Directory.CreateDirectory(Work);
                if (new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace < info.Size + (600L << 20)) throw new SetupException("The update needs 700 MB of free disk space.");
                var zip = Path.Combine(Work, Asset);
                Download(info, zip, report, cancelled);
                report(90, "Unpacking");
                var fresh = Path.Combine(Work, "new");
                ZipFile.ExtractToDirectory(zip, fresh);
                var top = Directory.GetDirectories(fresh).FirstOrDefault(d => File.Exists(Path.Combine(d, @"app\setup.txt")) && File.Exists(Path.Combine(d, "JumanjiLauncher.exe")));
                if (top == null) throw new SetupException("The update is not complete.");
                if (cancelled()) throw new OperationCanceledException();
                report(97, "Installing");
                Swap(top);
                report(100, "Installed");
            }
            catch (InvalidDataException) { throw new SetupException("The downloaded file is damaged. Please try again."); }
            catch (WebException e) { throw new SetupException("The download failed: " + e.Message); }
            catch (IOException e) { throw new SetupException(e.Message); }
            catch (UnauthorizedAccessException e) { throw new SetupException("The launcher cannot write into its own folder. " + e.Message); }
            catch { if (!Directory.Exists(Old)) DeleteFolder(Work); throw; }
        }

        static void Download(UpdateInfo info, string to, Action<int, string> report, Func<bool> cancelled)
        {
            using (var sha = SHA256.Create())
            {
                long got = 0;
                using (var answer = Request(info.Url).GetResponse())
                using (var from = answer.GetResponseStream())
                using (var file = File.Create(to))
                {
                    var part = new byte[1 << 17];
                    int n, last = -1;
                    while ((n = from.Read(part, 0, part.Length)) > 0)
                    {
                        if (cancelled()) throw new OperationCanceledException();
                        got += n;
                        if (got > info.Size) break;
                        file.Write(part, 0, n);
                        sha.TransformBlock(part, 0, n, null, 0);
                        int percent = (int)(89 * got / Math.Max(1, info.Size));
                        if (percent != last) report(last = percent, "Downloading (" + (got >> 20) + " of " + (info.Size >> 20) + " MB)");
                    }
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                if (got != info.Size || BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant() != info.Sha256)
                    throw new SetupException("The downloaded file is not the one that was published (incomplete or changed on the way). Nothing was installed; please try again.");
            }
        }

        // Windows lets a running program be renamed, so the launcher can make room for its own successor.
        static void Swap(string top)
        {
            var self = Assembly.GetExecutingAssembly().Location;  // (whatever the player named it)
            var undo = new Stack<Action>();
            Directory.CreateDirectory(Old);
            try
            {
                foreach (var item in new[] { "app", "README.txt", "JumanjiLauncher.exe" })
                {
                    var source = Path.Combine(top, item);
                    var target = item.EndsWith(".exe") ? self : Path.Combine(Root, item);
                    var kept = Path.Combine(Old, item);
                    if (!File.Exists(source) && !Directory.Exists(source)) continue;
                    if (File.Exists(target) || Directory.Exists(target))
                    {
                        Move(target, kept);
                        undo.Push(() => Move(kept, target));
                    }
                    Move(source, target);
                    undo.Push(() => Move(target, source));
                }
            }
            catch
            {
                while (undo.Count > 0) undo.Pop()();
                DeleteFolder(Work);
                throw;
            }
        }

        static void Move(string from, string to)
        {
            for (int tries = 0; ; ++tries)
                try { Directory.Move(from, to); return; }  // (moves files too)
                catch (Exception e)
                {
                    // (a virus scanner may still be looking at the new files)
                    if (tries >= 20 || !(e is IOException || e is UnauthorizedAccessException)) throw;
                    Thread.Sleep(250);
                }
        }

        static void DeleteFolder(string folder)
        {
            for (int i = 0; Directory.Exists(folder) && i < 20; ++i)
                try { Directory.Delete(folder, true); } catch (IOException) { Thread.Sleep(250); } catch (UnauthorizedAccessException) { Thread.Sleep(250); }
        }

        // At every start, before anything else: an update that was cut off halfway (no power) is undone, and what an update left is removed.
        public static void CleanUp()
        {
            try
            {
                if (!Directory.Exists(Work)) return;
                var app = Path.Combine(Root, "app");
                if (!Directory.Exists(app) && Directory.Exists(Path.Combine(Old, "app"))) Directory.Move(Path.Combine(Old, "app"), app);
                new Thread(() => { try { DeleteFolder(Work); } catch { } }) { IsBackground = true }.Start();
            }
            catch { }
        }

        public static void Restart()
        {
            var info = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--updated") { UseShellExecute = false, WorkingDirectory = Root };
            info.EnvironmentVariables["JUMANJI_TEST"] = Environment.GetEnvironmentVariable("JUMANJI_TEST_AFTER") ?? "";
            Process.Start(info);
        }
    }
}
