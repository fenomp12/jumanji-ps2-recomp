// First start: from the player's own disc image to a game that is ready to play. Reads the disc (ISO, or BIN/CUE with raw sectors, also
// inside a ZIP), takes the game's program from it, translates it with the bundled recompiler and compiles the result with the bundled
// compiler. Nothing of the game comes with the launcher: app\setup.txt only says where in the program the parts are.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace JumanjiLauncher
{
    // Where things are. A release has everything in app\ and puts the game into game\; the project folder itself uses its own build.
    static class Paths
    {
        public static readonly string Root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static readonly string App = Path.Combine(Root, "app");
        public static readonly string Recomp = Path.Combine(Root, @"tools\ps2-native-recomp");
        public static readonly bool Release = File.Exists(Path.Combine(App, "setup.txt"));
        public static string Data { get { return Release ? Path.Combine(Root, "game") : Path.Combine(Recomp, @"games\jumanji"); } }
        public static string Disc { get { return Path.Combine(Data, "disc.iso"); } }
        public static string Log { get { return Path.Combine(Data, "play.log"); } }
        public static string Exe
        {
            get
            {
                if (Release) return Path.Combine(Data, "ps2run.exe");
                var tuned = Path.Combine(Recomp, @"build\native-jumanji\ps2run_pgo.exe");
                return File.Exists(tuned) ? tuned : Path.Combine(Recomp, @"build\native-jumanji\ps2run.exe");
            }
        }
        public static bool Ready { get { return File.Exists(Exe) && File.Exists(Disc); } }
    }

    class SetupException : Exception { public SetupException(string message) : base(message) { } }

    // A PS2 disc image as 2048-byte sectors, whatever the file holds.
    class DiscImage : IDisposable
    {
        readonly Stream file;
        readonly int sectorSize, dataAt;
        public readonly long Sectors;

        public DiscImage(Stream s)
        {
            file = s;
            var head = new byte[32];
            s.Position = 0;
            ReadFully(head, 32);
            bool raw = head[0] == 0 && head[11] == 0;
            for (int i = 1; i <= 10; ++i) raw &= head[i] == 0xFF;
            if (raw)
            {
                sectorSize = 2352;
                dataAt = head[15] == 2 ? 24 : 16;
            }
            else
            {
                sectorSize = 2048;
                dataAt = 0;
            }
            var volume = new byte[2048];
            if (s.Length < 17L * sectorSize) throw new SetupException("This file is too small to be a PS2 disc image.");
            Read(16, volume);
            if (volume[0] != 1 || Encoding.ASCII.GetString(volume, 1, 5) != "CD001") throw new SetupException("This file is not a PS2 disc image (no disc file system was found in it).");
            Sectors = BitConverter.ToUInt32(volume, 80);
            if (s.Length / sectorSize < Sectors)
                throw new SetupException("This disc image is incomplete: it has " + (s.Length / sectorSize * 2048 >> 20) + " MB of " + (Sectors * 2048 >> 20) + " MB. Copy or make it again.");
            root = volume.Skip(156).Take(34).ToArray();
        }
        readonly byte[] root;

        void ReadFully(byte[] to, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = file.Read(to, got, count - got);
                if (n <= 0) throw new SetupException("The disc image ends too early: the file is damaged or incomplete.");
                got += n;
            }
        }

        public void Read(long sector, byte[] to)
        {
            file.Position = sector * sectorSize + dataAt;
            ReadFully(to, 2048);
        }

        public byte[] ReadFile(string name)
        {
            uint at = BitConverter.ToUInt32(root, 2), size = BitConverter.ToUInt32(root, 10);
            var sector = new byte[2048];
            for (uint s = 0; s * 2048 < size; ++s)
            {
                Read(at + s, sector);
                for (int p = 0; p < 2048 && sector[p] != 0; p += sector[p])
                {
                    var entry = Encoding.ASCII.GetString(sector, p + 33, Math.Min(sector[p + 32], 2048 - p - 33));
                    if (!string.Equals(entry.Split(';')[0], name, StringComparison.OrdinalIgnoreCase)) continue;
                    uint from = BitConverter.ToUInt32(sector, p + 2), bytes = BitConverter.ToUInt32(sector, p + 10);
                    if (bytes > 64u << 20) throw new SetupException("The disc image is damaged.");
                    var data = new byte[bytes];
                    var part = new byte[2048];
                    for (uint done = 0; done < bytes; done += 2048)
                    {
                        Read(from + done / 2048, part);
                        Array.Copy(part, 0, data, done, Math.Min(2048, bytes - done));
                    }
                    return data;
                }
            }
            return null;
        }

        public void Dispose() { file.Dispose(); }
    }

    class SetupJob
    {
        public const string FileFilter = "PS2 disc images (*.iso;*.bin;*.cue;*.img;*.zip)|*.iso;*.bin;*.cue;*.img;*.zip|All files|*.*";
        readonly string source;
        readonly Action<int, string> report;
        readonly List<Process> processes = new List<Process>();
        volatile bool cancelled;
        string unpacked;

        public SetupJob(string source, Action<int, string> report) { this.source = source; this.report = report; }

        public void Cancel()
        {
            cancelled = true;
            lock (processes) foreach (var p in processes) try { p.Kill(); } catch { }
        }

        void Check() { if (cancelled) throw new OperationCanceledException(); }

        // Opens what the player chose: a .cue leads to its .bin, a .zip to the image in it.
        Stream Open(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".cue")
            {
                foreach (var line in File.ReadAllLines(path))
                {
                    var t = line.Trim();
                    if (!t.StartsWith("FILE", StringComparison.OrdinalIgnoreCase)) continue;
                    int a = t.IndexOf('"'), b = t.LastIndexOf('"');
                    var name = b > a ? t.Substring(a + 1, b - a - 1) : t.Split(' ')[1];
                    var bin = Path.Combine(Path.GetDirectoryName(path), Path.GetFileName(name));
                    if (!File.Exists(bin)) bin = Path.ChangeExtension(path, ".bin");
                    if (!File.Exists(bin)) throw new SetupException("The .cue file needs its .bin file next to it: " + Path.GetFileName(name));
                    return Open(bin);
                }
                throw new SetupException("This .cue file names no disc image.");
            }
            if (ext == ".zip")
            {
                using (var zip = ZipFile.OpenRead(path))
                {
                    var entry = zip.Entries.Where(e => new[] { ".iso", ".bin", ".img" }.Contains(Path.GetExtension(e.FullName).ToLowerInvariant())).OrderByDescending(e => e.Length).FirstOrDefault();
                    if (entry == null) throw new SetupException("There is no .iso or .bin in this ZIP file.");
                    report(1, "Unpacking " + entry.Name);
                    unpacked = Path.Combine(Paths.Data, "unpacked.tmp");
                    entry.ExtractToFile(unpacked, true);
                }
                return File.OpenRead(unpacked);
            }
            if (ext == ".7z" || ext == ".rar" || ext == ".chd") throw new SetupException("Please unpack this " + ext + " file first, then choose the .iso or .bin in it.");
            return File.OpenRead(path);
        }

        int Run(string exe, string arguments, string folder, out string output)
        {
            var text = new StringBuilder();
            var info = new ProcessStartInfo(exe, arguments) { WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            using (var p = new Process { StartInfo = info })
            {
                DataReceivedEventHandler take = (s, e) => { if (e.Data != null) lock (text) if (text.Length < 200000) text.AppendLine(e.Data); };
                p.OutputDataReceived += take;
                p.ErrorDataReceived += take;
                lock (processes)
                {
                    Check();
                    p.Start();
                    processes.Add(p);
                }
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                lock (processes) processes.Remove(p);
                output = text.ToString();
                Check();
                return p.ExitCode;
            }
        }

        void Must(string what, string exe, string arguments, string folder)
        {
            string output;
            int code = Run(exe, arguments, folder, out output);
            if (code != 0) throw new SetupException(what + " failed (code " + code + ").\n" + Tail(output));
        }

        static string Tail(string s) { return s.Length > 700 ? "..." + s.Substring(s.Length - 700) : s; }

        static void Fresh(string folder)
        {
            for (int i = 0; Directory.Exists(folder) && i < 5; ++i)
                try { Directory.Delete(folder, true); } catch (IOException) { Thread.Sleep(300); } catch (UnauthorizedAccessException) { Thread.Sleep(300); }
            Directory.CreateDirectory(folder);
        }

        // Runs on a thread of its own. Throws SetupException with a message for the player, or OperationCanceledException.
        public void Run()
        {
            var data = Paths.Data;
            var work = Path.Combine(data, "build");
            try
            {
                try { Fresh(work); }
                catch (Exception e) { throw new SetupException("The launcher cannot write into its own folder. Move it to a normal folder (Desktop, Documents, Games) and try again.\n" + e.Message); }
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(data)));
                if (drive.AvailableFreeSpace < 1L << 30) throw new SetupException("Setup needs 1 GB of free disk space on " + drive.Name);

                // --- the plan: which program, and where its vector unit programs are ---
                var want = new Dictionary<string, string>();
                var pieces = new List<string[]>();
                foreach (var raw in File.ReadAllLines(Path.Combine(Paths.App, "setup.txt")))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    var words = line.Split(' ');
                    if (words[0] == "vu") pieces.Add(words);
                    else want[words[0]] = words[1];
                }

                report(1, "Checking the disc image");
                byte[] program;
                using (var disc = new DiscImage(Open(source)))
                {
                    var cnf = disc.ReadFile("SYSTEM.CNF");
                    if (cnf == null) throw new SetupException("This is not a PlayStation 2 game disc.");
                    program = disc.ReadFile(want["program"]);
                    var boot = Encoding.ASCII.GetString(cnf).Split('\n').FirstOrDefault(l => l.Trim().StartsWith("BOOT2", StringComparison.OrdinalIgnoreCase)) ?? "";
                    if (program == null || boot.IndexOf(want["program"], StringComparison.OrdinalIgnoreCase) < 0)
                        throw new SetupException("This is another game, or another version of Jumanji.\nNeeded: Jumanji (Europe), SLES-54382.\nFound: " + (boot.Length == 0 ? "a PlayStation 1 disc" : boot.Substring(boot.IndexOf('=') + 1).Trim()));
                    string hash;
                    using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(program)).Replace("-", "").ToLowerInvariant();
                    if (hash != want["sha256"]) throw new SetupException("The game's program on this disc is not the original one (a modified or damaged image). Use an unmodified image of your disc.");

                    var target = Paths.Disc;
                    bool same = string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase);
                    if (!same)
                    {
                        var sector = new byte[2048];
                        using (var o = new FileStream(target + ".part", FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                            for (long s = 0; s < disc.Sectors; ++s)
                            {
                                disc.Read(s, sector);
                                o.Write(sector, 0, 2048);
                                if (s % 2048 != 0) continue;
                                Check();
                                report(1 + (int)(9 * s / disc.Sectors), "Copying the game");
                            }
                        File.Delete(target);
                        File.Move(target + ".part", target);
                    }
                }

                // --- machine code to C++ --- (short relative names: a folder with any letters in its path works)
                report(10, "Translating the game's code");
                File.WriteAllBytes(Path.Combine(work, "game.elf"), program);
                File.WriteAllText(Path.Combine(work, "entries.txt"), "");
                Directory.CreateDirectory(Path.Combine(work, "gen"));
                foreach (var w in pieces)
                {
                    var memory = new byte[int.Parse(w[2])];
                    foreach (var part in w.Skip(3))
                    {
                        var n = part.Split(':').Select(int.Parse).ToArray();
                        Array.Copy(program, n[1], memory, n[0], n[2]);
                    }
                    var file = Path.Combine(work, w[1].Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllBytes(file, memory);
                }
                Must("Translating the game", Path.Combine(Paths.App, "eerecomp.exe"), "game.elf --entries entries.txt --out gen", work);
                report(13, "Translating the graphics programs");
                Must("Translating the graphics programs", Path.Combine(Paths.App, "vurecomp.exe"), "vu1 gen --vu0-dir vu0 --elf game.elf", work);

                // --- compile ---
                var clang = Path.Combine(Paths.App, @"cc\bin\clang++.exe");
                var units = new DirectoryInfo(Path.Combine(work, "gen")).GetFiles("*.cpp").OrderByDescending(f => f.Length).ToArray();
                long total = units.Sum(f => f.Length) + 1, done = 0;
                int next = -1, finished = 0;
                int jobs = Math.Max(1, Math.Min(Environment.ProcessorCount, (int)(FreeMemory() / (500L << 20))));
                Exception failed = null;
                report(15, "Compiling the game (0 of " + units.Length + ")");
                var threads = new List<Thread>();
                for (int j = 0; j < jobs; ++j)
                {
                    var t = new Thread(() =>
                    {
                        for (; ; )
                        {
                            int i = Interlocked.Increment(ref next);
                            if (i >= units.Length || failed != null || cancelled) return;
                            try
                            {
                                var name = units[i].Name;
                                var flags = "@\"" + Path.Combine(Paths.App, "compile.txt").Replace('\\', '/') + "\" -I \"" + Path.Combine(Paths.App, "include").Replace('\\', '/') + "\" -Igen -c gen/" + name + " -o gen/" + name + ".o";
                                string output;
                                int code = Run(clang, flags, work, out output);
                                // (short of memory with many at once: one more try, alone, and less optimised as the last way out)
                                if (code != 0) lock (units) code = Run(clang, flags, work, out output);
                                if (code != 0) lock (units) code = Run(clang, flags + " -O1", work, out output);
                                if (code != 0) throw new SetupException("Compiling " + name + " failed (code " + code + ").\n" + Tail(output));
                                long d = Interlocked.Add(ref done, units[i].Length);
                                report(15 + (int)(80 * d / total), "Compiling the game (" + Interlocked.Increment(ref finished) + " of " + units.Length + ")");
                            }
                            catch (Exception e) { if (failed == null) failed = e; }
                        }
                    });
                    t.IsBackground = true;
                    t.Start();
                    threads.Add(t);
                }
                foreach (var t in threads) t.Join();
                Check();
                if (failed != null) throw failed is SetupException ? failed : new SetupException(failed.Message);

                // --- link ---
                report(96, "Putting it together");
                var lib = Path.Combine(Paths.App, "lib").Replace('\\', '/');
                var link = new StringBuilder();
                foreach (var o in Directory.GetFiles(Path.Combine(Paths.App, @"lib\host"), "*.obj")) link.AppendLine("\"" + o.Replace('\\', '/') + "\"");
                foreach (var u in units) link.AppendLine("gen/" + u.Name + ".o");
                foreach (var raw in File.ReadAllLines(Path.Combine(Paths.App, "link.txt"))) if (raw.Trim().Length > 0) link.AppendLine(raw.Trim().Replace("{lib}", lib));
                File.WriteAllText(Path.Combine(work, "link.rsp"), link.ToString(), new UTF8Encoding(false));
                Must("Putting the game together", clang, "@link.rsp -o ps2run.exe", work);

                report(98, "Finishing");
                foreach (var f in Directory.GetFiles(Path.Combine(Paths.App, "files"))) 
                {
                    var to = Path.Combine(data, Path.GetFileName(f));
                    File.Copy(f, to, true);
                }
                var exe = Path.Combine(data, "ps2run.exe");
                File.Delete(exe);
                File.Move(Path.Combine(work, "ps2run.exe"), exe);
                // which engine it was made with: after an update that brings another one, the launcher makes it again
                var mark = Path.Combine(Paths.App, "engine.txt");
                if (File.Exists(mark)) File.Copy(mark, Path.Combine(data, "engine.txt"), true);
                report(100, "Ready");
            }
            catch (InvalidDataException) { throw new SetupException("This ZIP file is damaged."); }
            catch (Win32Exception e) { throw new SetupException("A part of the launcher could not be started (an antivirus may have blocked it): " + e.Message); }
            catch (IOException e) { throw new SetupException(e.Message); }
            catch (UnauthorizedAccessException e) { throw new SetupException(e.Message); }
            finally
            {
                try { if (unpacked != null) File.Delete(unpacked); } catch { }
                try { File.Delete(Paths.Disc + ".part"); } catch { }
                try { Directory.Delete(work, true); } catch { }
            }
        }

        static long FreeMemory()
        {
            var m = new Native.MEMORYSTATUSEX();
            m.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MEMORYSTATUSEX));
            return Native.GlobalMemoryStatusEx(ref m) ? (long)m.ullAvailPhys : 4L << 30;
        }
    }
}
