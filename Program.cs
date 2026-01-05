using System;
using System.Windows.Forms;

namespace WindowRestore
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Create and run with the form to ensure message loop processes hotkeys
            using (var trayApp = new WindowRestoreApp())
            {
                Application.Run(trayApp);  // Pass the form to Application.Run!
            }
        }
    }
}
