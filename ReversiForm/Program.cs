using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ReversiForm
{
    static class Program
    {
        /// <summary>
        /// アプリケーションの表示設定を構成します。
        /// </summary>
        static void ConfigureLook()
        {
            Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetDefaultFont(SystemFonts.DefaultFont);
        }

        /// <summary>
        /// アプリケーションのメイン エントリ ポイントです。
        /// </summary>
        [STAThread]
        static void Main()
        {
            ConfigureLook();
            Application.Run(new Reversi());
        }
    }
}
