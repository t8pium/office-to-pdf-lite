using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

internal static class Program
{
    private const string Title = "Office to PDF Lite";
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length != 1)
        {
            Info("Open a .pptx, .docx or .xlsx file with this app. See README.md for setup.");
            return;
        }
        try
        {
            string home = AppDomain.CurrentDomain.BaseDirectory;
            string engine = Path.Combine(home, "office2pdf.exe");
            string viewer = LocateSumatra(home);
            if (viewer == null)
                throw new IOException("Install SumatraPDF or set sumatra-path.txt to its full executable path.");

            string notice = Converter.Run(args[0], engine, viewer,
                File.Exists(Path.Combine(home, "recycle-pptx.enabled")),
                delegate(string source) {
                    FileSystem.DeleteFile(source, UIOption.OnlyErrorDialogs,
                        RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                });
            if (notice != null) Info(notice);
        }
        catch (Exception e)
        {
            Info(e.Message + "\n\nCheck the source and output before trying again.");
        }
    }

    private static void Info(string message)
    {
        MessageBox.Show(message, Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static string FirstFile(params string[] paths)
    {
        foreach (string p in paths)
            if (!String.IsNullOrEmpty(p) && File.Exists(p)) return p;
        return null;
    }

    private static string LocateSumatra(string home)
    {
        string config = Path.Combine(home, "sumatra-path.txt");
        if (File.Exists(config))
        {
            string custom = File.ReadAllText(config).Trim().Trim('"');
            if (!Path.IsPathRooted(custom) || !File.Exists(custom) ||
                !String.Equals(Path.GetFileName(custom), "SumatraPDF.exe", StringComparison.OrdinalIgnoreCase))
                throw new IOException("sumatra-path.txt must contain the full path to SumatraPDF.exe.");
            return custom;
        }
        string userRegistry = AppPath(Registry.CurrentUser);
        string machineRegistry = AppPath(Registry.LocalMachine);
        return FirstFile(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SumatraPDF", "SumatraPDF.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SumatraPDF", "SumatraPDF.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "SumatraPDF", "SumatraPDF.exe"),
            userRegistry, machineRegistry);
    }

    private static string AppPath(RegistryKey root)
    {
        try
        {
            using (RegistryKey key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\SumatraPDF.exe"))
                return key == null ? null : key.GetValue(null) as string;
        }
        catch { return null; }
    }
}

internal static class Converter
{
    // A null result means success without a notice. The recycle delegate is injectable
    // so automated tests never delete a real document.
    internal static string Run(string input, string engine, string viewer,
        bool recyclePptx, Action<string> recycle)
    {
        string work = null, partial = null;
        try
        {
            string source = Path.GetFullPath(input);
            string ext = Path.GetExtension(source).ToLowerInvariant();
            if (ext != ".pptx" && ext != ".docx" && ext != ".xlsx")
                throw new IOException("Supported formats: PPTX, DOCX, XLSX.");
            if (!File.Exists(source)) throw new IOException("The source file does not exist.");
            if (!File.Exists(engine)) throw new IOException("office2pdf.exe is missing. See installation instructions.");
            if (!File.Exists(viewer)) throw new IOException("SumatraPDF.exe is missing.");

            string parent = Path.GetDirectoryName(source);
            string pdf = Path.ChangeExtension(source, ".pdf");
            if (File.Exists(pdf) || Directory.Exists(pdf))
                throw new IOException("A PDF with the same name already exists. Neither file was replaced.");

            work = Path.Combine(Path.GetTempPath(), "OfficeToPdfLite-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            string snapshot = Path.Combine(work, "input" + ext);
            string output = Path.Combine(work, "input.pdf");
            byte[] originalHash;
            using (FileStream original = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                using (FileStream copy = File.Create(snapshot)) original.CopyTo(copy);
                original.Position = 0;
                using (SHA256 sha = SHA256.Create()) originalHash = sha.ComputeHash(original);
            }

            string arguments = Quote(snapshot) + " -o " + Quote(output);
            if (ext == ".pptx") arguments += " --include-hidden-slides";
            string stdout, stderr;
            RunEngine(engine, arguments, out stdout, out stderr);
            if (!ValidPdf(output))
                throw new IOException("No plausible completed PDF was produced. The original was kept.");

            // Staging in the destination directory permits an atomic, non-overwriting move.
            partial = Path.Combine(parent, ".office-to-pdf-" + Guid.NewGuid().ToString("N") + ".tmp");
            File.Copy(output, partial, false);
            if (!ValidPdf(partial) || !SameHash(partial, HashFile(output)))
                throw new IOException("PDF copy failed verification. Original kept.");
            File.Move(partial, pdf);
            partial = null;

            using (Process launched = Process.Start(new ProcessStartInfo(viewer, Quote(pdf)) {
                UseShellExecute = false
            }))
            {
                if (launched == null) throw new IOException("Could not launch the viewer. Both files were kept.");
            }

            // DOCX and XLSX are always preserved. The PPTX flag is explicitly opt-in.
            if (ext != ".pptx" || !recyclePptx) return null;
            if (!String.IsNullOrWhiteSpace(stderr) || HasWarning(stdout))
                return "PDF opened, but conversion produced diagnostics. Original kept.\n" + stderr;
            if (!File.Exists(source) || !SameHash(source, originalHash))
                return "PDF opened. Original disappeared or changed; no recycling requested.";
            if (!SafeRecyclePath(source))
                return "PDF opened. Original kept because the path is not eligible for automatic recycling.";

            try { recycle(source); }
            catch (Exception e) { return "PDF opened, but recycling failed: " + e.Message; }
            return null;
        }
        finally
        {
            try { if (partial != null && File.Exists(partial)) File.Delete(partial); } catch {}
            try { if (work != null && Directory.Exists(work)) Directory.Delete(work, true); } catch {}
        }
    }

    private static void RunEngine(string engine, string args, out string stdout, out string stderr)
    {
        StringBuilder output = new StringBuilder(), errors = new StringBuilder();
        bool stderrSeen = false, warningSeen = false;
        object sync = new object();
        using (Process process = new Process())
        {
            process.StartInfo = new ProcessStartInfo(engine, args) {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                if (e.Data == null) return;
                lock (sync) {
                    if (HasWarning(e.Data)) warningSeen = true;
                    if (output.Length < 12000) output.AppendLine(e.Data);
                }
            };
            process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                if (e.Data == null) return;
                lock (sync) {
                    if (!String.IsNullOrWhiteSpace(e.Data)) stderrSeen = true;
                    if (errors.Length < 12000) errors.AppendLine(e.Data);
                }
            };
            if (!process.Start()) throw new IOException("Could not start office2pdf.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            if (!process.WaitForExit(300000))
            {
                try { process.Kill(); } catch {}
                throw new IOException("Conversion timed out. Original kept.");
            }
            process.WaitForExit();
            lock (sync) {
                stdout = output.ToString() + (warningSeen ? "\nwarning detected" : "");
                stderr = errors.ToString() + (stderrSeen ? "\nconverter diagnostics detected" : "");
            }
            if (process.ExitCode != 0)
                throw new IOException("office2pdf failed (exit " + process.ExitCode + "). Original kept.\n" + stderr);
        }
    }

    private static bool HasWarning(string text)
    {
        return text.IndexOf("warn", StringComparison.OrdinalIgnoreCase) >= 0 ||
            text.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool SafeRecyclePath(string source)
    {
        // Reject removable/network drives and reparse-point ancestors, not just the file.
        if (new DriveInfo(Path.GetPathRoot(source)).DriveType != DriveType.Fixed) return false;
        string cursor = source;
        while (!String.IsNullOrEmpty(cursor))
        {
            if ((File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0) return false;
            cursor = Path.GetDirectoryName(cursor);
        }
        // Known OneDrive locations may contain ordinary files without reparse points.
        foreach (string key in new string[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" })
        {
            string root = Environment.GetEnvironmentVariable(key);
            if (String.IsNullOrWhiteSpace(root)) continue;
            string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (source.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }

    private static byte[] HashFile(string source)
    {
        using (FileStream stream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (SHA256 sha = SHA256.Create())
            return sha.ComputeHash(stream);
    }

    private static bool SameHash(string source, byte[] expected)
    {
        byte[] actual = HashFile(source);
        if (actual.Length != expected.Length) return false;
        for (int i = 0; i < actual.Length; i++) if (actual[i] != expected[i]) return false;
        return true;
    }

    // These are plausibility checks, not a PDF parser or a visual fidelity guarantee.
    internal static bool ValidPdf(string path)
    {
        if (!File.Exists(path)) return false;
        using (FileStream f = File.OpenRead(path))
        {
            if (f.Length < 100) return false;
            byte[] first = new byte[5];
            if (f.Read(first, 0, 5) != 5 || Encoding.ASCII.GetString(first) != "%PDF-") return false;
            int count = (int)Math.Min(4096L, f.Length);
            f.Seek(-count, SeekOrigin.End);
            byte[] tail = new byte[count];
            int pos = 0;
            while (pos < count) {
                int n = f.Read(tail, pos, count - pos);
                if (n == 0) break;
                pos += n;
            }
            return Encoding.ASCII.GetString(tail, 0, pos).TrimEnd(' ' , '\r', '\n', '\t', '\f', '\0').EndsWith("%%EOF", StringComparison.Ordinal);
        }
    }

    // Windows file names cannot contain double quotes; all paths here are file paths.
    private static string Quote(string path) { return "\"" + path + "\""; }
}
