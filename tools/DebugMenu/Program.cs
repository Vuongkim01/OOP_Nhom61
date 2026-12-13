using System;
using System.Windows.Forms;

namespace TamQuoc.DebugMenu
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--smoke-auto")
                return SmokeChecks.Run(null, args[1]).GetAwaiter().GetResult();
            if (args.Length == 3 && args[0] == "--smoke-session")
                return SmokeChecks.Run(args[1], args[2]).GetAwaiter().GetResult();
            if (args.Length == 4 && args[0] == "--probe-builds")
                return BuildChecks.Run(args[1], args[2], args[3]);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MenuForm());
            return 0;
        }
    }
}
