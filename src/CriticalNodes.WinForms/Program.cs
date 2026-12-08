using System.Text;

namespace CriticalNodes.WinForms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportError(e.Exception);
        try
        {
            string? shots = null;
            string? file = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--shots" && i + 1 < args.Length) shots = args[++i];
                else if (args[i] == "--open" && i + 1 < args.Length) file = args[++i];
            }
            using var form = new MainForm(file, shots);
            Application.Run(form);
            return form.SmokeTestFailures == 0 ? 0 : 1;
        }
        catch (Exception ex)
        {
            ReportError(ex);
            return 1;
        }
    }

    private static void ReportError(Exception ex)
    {
        string log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CriticalNodes", "error.log");
        try { Directory.CreateDirectory(Path.GetDirectoryName(log)!); File.AppendAllText(log, $"{DateTime.Now:O} {ex}\n", Encoding.UTF8); } catch (IOException) { }
        MessageBox.Show($"{ex.Message}\n\nError details: {log}", "Critical Nodes", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
