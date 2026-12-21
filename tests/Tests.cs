using System;
using System.IO;

internal static class Tests
{
    private static string root;
    private static string engine;
    private static string viewer;
    private static int checks;
    private static bool recycled;
    private static void Check(bool value, string description)
    {
        if (!value) throw new Exception("FAIL: " + description);
        checks++;
        Console.WriteLine("PASS: " + description);
    }
    private static string Source(string stem, string ext)
    {
        string p = Path.Combine(root, stem + ext);
        File.WriteAllText(p, "synthetic input");
        return p;
    }
    private static void Run(string source, bool optIn, string mode)
    {
        recycled = false;
        Environment.SetEnvironmentVariable("OF2PDF_TEST_MODE", mode);
        Environment.SetEnvironmentVariable("OF2PDF_TEST_SOURCE", source);
        Converter.Run(source, engine, viewer, optIn,
            delegate(string p) { Check(p == source, "recycle request targets original"); recycled = true; });
    }
    private static bool Throws(string source, bool optIn, string mode)
    {
        try { Run(source, optIn, mode); return false; }
        catch (IOException) { return true; }
    }
    private static int Main(string[] args)
    {
        engine = Path.GetFullPath(args[0]);
        viewer = Path.GetFullPath(args[1]);
        root = Path.Combine(Path.GetTempPath(), "OfficeToPdf tests " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string pptx = Source("preserve presentation", ".pptx");
            Run(pptx, false, "");
            Check(File.Exists(Path.ChangeExtension(pptx, ".pdf")) && File.Exists(pptx) && !recycled, "PPTX default preserves original");
            Check(Throws(pptx, true, "") && File.Exists(pptx) && !recycled, "existing PDF refuses overwrite");
            string docx = Source("word", ".docx");
            Run(docx, true, "");
            Check(File.Exists(Path.ChangeExtension(docx, ".pdf")) && File.Exists(docx) && !recycled, "DOCX always preserved");
            string xlsx = Source("excel", ".xlsx");
            Run(xlsx, true, "");
            Check(File.Exists(Path.ChangeExtension(xlsx, ".pdf")) && File.Exists(xlsx) && !recycled, "XLSX always preserved");
            string recycle = Source("opt in", ".pptx");
            Run(recycle, true, "");
            Check(recycled, "eligible opt-in PPTX requests recycle");
            foreach (string mode in new string[] { "stderr", "stdout", "changed" })
            {
                string f = Source(mode, ".pptx");
                Run(f, true, mode);
                Check(File.Exists(f) && !recycled && File.Exists(Path.ChangeExtension(f, ".pdf")), mode + " preserves PPTX");
            }
            foreach (string mode in new string[] { "fail", "bad", "trailing" })
            {
                string f = Source(mode, ".pptx");
                Check(Throws(f, true, mode) && File.Exists(f) && !recycled && !File.Exists(Path.ChangeExtension(f, ".pdf")), mode + " rejects and preserves source");
            }
            string removed = Source("removed source", ".pptx");
            Run(removed, true, "removed");
            Check(!recycled && File.Exists(Path.ChangeExtension(removed, ".pdf")), "missing original after conversion does not request recycling");
            string unicode = Source("Unicode \u0645\u062B\u0627\u0644 & spaces", ".PPTX");
            Run(unicode, false, "");
            Check(File.Exists(Path.ChangeExtension(unicode, ".pdf")) && !recycled, "Unicode and special-character paths supported");
            string cloud = Source("cloud", ".pptx");
            string oldOneDrive = Environment.GetEnvironmentVariable("OneDrive");
            try {
                Environment.SetEnvironmentVariable("OneDrive", root);
                Run(cloud, true, "");
                Check(File.Exists(cloud) && !recycled && File.Exists(Path.ChangeExtension(cloud, ".pdf")), "known sync root preserves original");
            } finally { Environment.SetEnvironmentVariable("OneDrive", oldOneDrive); }
            Check(Throws(Source("unsupported", ".txt"), true, ""), "unsupported extension rejected");
            string originalViewer = viewer;
            viewer = Path.Combine(root, "missing-viewer.exe");
            string missing = Source("viewer missing", ".pptx");
            Check(Throws(missing, true, "") && File.Exists(missing) && !recycled, "missing viewer preserves source");
            viewer = originalViewer;
            Console.WriteLine("All " + checks + " checks passed.");
            return 0;
        }
        finally
        {
            Environment.SetEnvironmentVariable("OF2PDF_TEST_MODE", null);
            Environment.SetEnvironmentVariable("OF2PDF_TEST_SOURCE", null);
            Directory.Delete(root, true);
        }
    }
}
