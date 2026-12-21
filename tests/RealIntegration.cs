using System;
using System.IO;
using System.Diagnostics;
internal static class RealIntegration
{
    private static int Main(string[] args)
    {
        string engine = Path.GetFullPath(args[0]);
        string viewer = Path.GetFullPath(args[1]);
        string fixtures = Path.GetFullPath(args[2]);
        foreach (string file in Directory.GetFiles(fixtures))
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext != ".pptx" && ext != ".docx" && ext != ".xlsx") continue;
            string before = Convert.ToBase64String(File.ReadAllBytes(file));
            Stopwatch timer = Stopwatch.StartNew();
            string notice = Converter.Run(file, engine, viewer, false,
                delegate(string path) { throw new Exception("Unexpected recycling request"); });
            timer.Stop();
            if (notice != null || !File.Exists(file) || before != Convert.ToBase64String(File.ReadAllBytes(file)))
                throw new Exception("Source preservation failed: " + file);
            if (!Converter.ValidPdf(Path.ChangeExtension(file, ".pdf"))) throw new Exception("PDF missing or invalid: " + file);
            Console.WriteLine("REAL ENGINE PASS: " + Path.GetFileName(file) + " (" + timer.ElapsedMilliseconds + " ms; source preserved)");
        }
        return 0;
    }
}
