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
            Reversi form = new Reversi();
            form.mUpdater = UpdateHost.Create(form);
            // Starting it inside Reversi would also connect tools and try-forms.ps1 to GitHub.
            bool started = false;
            form.Shown += async (sender, e) =>
            {
                if (started) return;
                started = true;
                await form.mUpdater.startAsync();
            };
            Application.Run(form);
        }
    }
}
