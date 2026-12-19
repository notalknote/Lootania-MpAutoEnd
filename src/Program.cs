using System;
using System.Windows.Forms;

namespace MpAutoEnd
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            NativeMethods.EnableHighDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
