using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ReversiForm
{
	////////////////////////////////////////////////////////////////////////////////
	/// @class		UpdateHost
	/// @brief		更新処理をWindows Formsアプリへ接続します。
	////////////////////////////////////////////////////////////////////////////////
	public sealed class UpdateHost : IReversiUpdateHost
	{
		/// @brief アンインストール情報のレジストリキー
		private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{026E89CF-C5D6-4E92-B186-33AF643270BF}_is1";
		/// @brief メインウィンドウ
		private readonly Reversi window;
		/// @brief 更新ホストを初期化します。
		/// @param window メインウィンドウ
		public UpdateHost(Reversi window) { this.window = window; }
		/// @brief アプリのバージョン
		public string version
		{
			get { Version value = typeof(UpdateHost).Assembly.GetName().Version; return value.Major + "." + value.Minor + "." + value.Build; }
		}
		/// @brief インストーラー版がインストール済みか
		public bool installed => IsInstalled(Environment.ProcessPath);
		/// @brief 同じインストール先から別のアプリが起動中か
		public bool otherCopyOpen
		{
			get
			{
				string exePath = Environment.ProcessPath;
				if (string.IsNullOrWhiteSpace(exePath)) return false;
				try
				{
					foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exePath)))
					{
						using (process)
						{
							try
							{
								if (process.Id != Environment.ProcessId && string.Equals(process.MainModule?.FileName, exePath, StringComparison.OrdinalIgnoreCase)) return true;
							}
							catch { }
						}
					}
				}
				catch { }
				return false;
			}
		}
		/// @brief 現在時刻（UTC）
		public DateTimeOffset now => DateTimeOffset.UtcNow;
		/// @brief 指定した実行ファイルがインストーラー版か確認します。
		/// @param exePath 実行ファイルのパス
		/// @return インストーラー版ならtrue
		public static bool IsInstalled(string exePath)
		{
			try
			{
				if (string.IsNullOrWhiteSpace(exePath)) return false;
				using RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKey);
				string location = key?.GetValue("InstallLocation") as string;
				if (string.IsNullOrWhiteSpace(location)) return false;
				return string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(location)), Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(Path.GetFullPath(exePath))), StringComparison.OrdinalIgnoreCase);
			}
			catch { return false; }
		}
		/// @brief 確認ダイアログの所有ウィンドウを取得します。
		/// @param main メインウィンドウ
		/// @return 表示中の所有ウィンドウ
		private static Form GetOwner(Reversi main)
		{
			Form active = Form.ActiveForm;
			if (active != null && !active.IsDisposed && active.Visible) return active;
			return main != null && !main.IsDisposed && main.Visible ? main : null;
		}
		/// @brief 更新の確認を表示します。
		/// @param message 確認メッセージ
		/// @return はいを選択した場合true
		public bool ask(string message)
		{
			Form owner = GetOwner(window);
			return MessageBox.Show(owner, message, "Reversi", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
		}
		/// @brief 更新に関する案内を表示します。
		/// @param message 表示メッセージ
		public void tell(string message) { MessageBox.Show(GetOwner(window), message, "Reversi", MessageBoxButtons.OK, MessageBoxIcon.Information); }
		/// @brief 更新のダウンロード状況を表示します。
		/// @param value 進捗（負数で表示を戻します）
		public void progress(double value) { window.ShowUpdateProgress(value); }
		/// @brief ブラウザーでページを開きます。
		/// @param url ページのURL
		public void openPage(string url) { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
		/// @brief インストーラーを指定した引数で起動します。
		/// @param path インストーラーのパス
		/// @param arguments 起動引数
		public void startInstaller(string path, IReadOnlyList<string> arguments)
		{
			ProcessStartInfo info = new ProcessStartInfo(path) { UseShellExecute = false };
			foreach (string argument in arguments)
			{
				info.ArgumentList.Add(argument);
			}
			using Process process = Process.Start(info);
		}
		/// @brief アプリケーションを終了します。
		public void quit() { Application.Exit(); }
		/// @brief Windows Forms用の更新処理を生成します。
		/// @param window メインウィンドウ
		/// @return 更新処理
		public static ReversiUpdater Create(Reversi window) => new ReversiUpdater(new UpdateHost(window), new HttpClientHandler(), window.GetDataPath("Update.json"), Path.Combine(Path.GetTempPath(), "ReversiForm-update"));
	}
}
