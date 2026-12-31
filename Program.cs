using LiteRec.Forms;

namespace LiteRec;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            try
            {
                Directory.CreateDirectory(SettingsStore.DataDirectory);
                File.AppendAllText(
                    Path.Combine(SettingsStore.DataDirectory, "crash.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch
            {
                // Logging must never mask the original error.
            }
            MessageBox.Show(
                "LiteRec 遇到意外错误：\n" + e.Exception.Message,
                "LiteRec",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        };

        Application.Run(new MainForm());
    }
}
