using System;
using System.IO;
using System.Text;
internal static class FakeEngine
{
    private static int Main(string[] args)
    {
        if (args.Length < 3 || args[1] != "-o") return 2;
        string extension = Path.GetExtension(args[0]).ToLowerInvariant();
        if ((extension == ".pptx" && (args.Length != 4 || args[3] != "--include-hidden-slides")) ||
            (extension != ".pptx" && args.Length != 3)) return 3;
        string mode = Environment.GetEnvironmentVariable("OF2PDF_TEST_MODE") ?? "";
        if (mode == "fail") return 42;
        if (mode == "stderr") Console.Error.WriteLine("diagnostic");
        if (mode == "stdout") Console.WriteLine("warning: unsupported element");
        if (mode == "changed") File.AppendAllText(Environment.GetEnvironmentVariable("OF2PDF_TEST_SOURCE"), "changed");
        if (mode == "removed") File.Delete(Environment.GetEnvironmentVariable("OF2PDF_TEST_SOURCE"));
        File.WriteAllText(args[2], mode == "bad" ? "not a PDF" : "%PDF-1.4\n" + new string('X', 200) + "\n%%EOF\n" + (mode == "trailing" ? "unexpected bytes" : ""), Encoding.ASCII);
        return 0;
    }
}
