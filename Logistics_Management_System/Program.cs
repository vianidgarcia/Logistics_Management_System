using Logistics_Management_System.Config;
using Logistics_Management_System.UI;

namespace Logistics_Management_System
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm(new AppConfig()));
        }
    }
}