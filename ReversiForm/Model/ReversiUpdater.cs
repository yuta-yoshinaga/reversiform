using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ReversiForm
{
	/// <summary>更新確認とインストーラー起動をアプリ側へ依頼する窓口です。</summary>
	public interface IReversiUpdateHost
	{
		/// <summary>今の版です。(例: 2.1.0)</summary>
		string version { get; }
		/// <summary>インストーラーで入れたアプリならtrueです。zipから起動したアプリは入れ替えません。</summary>
		bool installed { get; }
		/// <summary>同じ実行ファイルのアプリがほかにも開いていればtrueです。開いたままだとインストーラーが入れ替えられません。</summary>
		bool otherCopyOpen { get; }
		/// <summary>今の時刻です。</summary>
		DateTimeOffset now { get; }
		/// <summary>質問して、承諾されたらtrueを返します。Enterで承諾にならないようにします。</summary>
		bool ask(string message);
		/// <summary>結果を知らせます。</summary>
		void tell(string message);
		/// <summary>ダウンロードの進み具合です。0から1で、長さが不明なら0、終わったら-1です。</summary>
		void progress(double value);
		/// <summary>ブラウザでページを開きます。</summary>
		void openPage(string url);
		/// <summary>インストーラーを起動します。起動できなければ例外を投げます。</summary>
		void startInstaller(string path, IReadOnlyList<string> arguments);
		/// <summary>アプリを終了します。</summary>
		void quit();
	}

	/// <summary>GitHub Releasesから更新を確認し、安全性を検証してインストーラーを起動します。</summary>
	public class ReversiUpdater
	{
		private const string Repository = "https://github.com/yuta-yoshinaga/reversiform";
		private const string Api = "https://api.github.com/repos/yuta-yoshinaga/reversiform/releases/latest";
		// $は末尾の改行を、\dは全角の数字も受け入れるので使いません。
		private static readonly Regex VersionPattern = new Regex(@"\A([0-9]+)\.([0-9]+)\.([0-9]+)\z", RegexOptions.CultureInvariant);
		private static readonly Regex DigestPattern = new Regex(@"\Asha256:[0-9a-fA-F]{64}\z", RegexOptions.CultureInvariant);
		private readonly IReversiUpdateHost host;
		private readonly HttpClient client;
		private readonly string stateFile;
		private readonly string updateDir;
		private readonly TimeSpan idleLimit;
		private long lastCheck;
		private bool auto;
		private Task runningCheck;
		private bool runningManual;

		/// <summary>更新確認に使うホスト、HTTP処理、状態ファイル、作業フォルダーを設定します。</summary>
		public ReversiUpdater(IReversiUpdateHost host, HttpMessageHandler handler, string stateFile, string updateDir, TimeSpan? idleLimit = null)
		{
			this.host = host;
			client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 4 * 1024 * 1024 };
			client.DefaultRequestHeaders.UserAgent.ParseAdd("ReversiForm"); // GitHub APIはUser-Agentのない要求を拒否します。
			this.stateFile = stateFile;
			this.updateDir = updateDir;
			this.idleLimit = idleLimit ?? TimeSpan.FromSeconds(60);
			auto = true;
			lastCheck = 0;
			try
			{
				using var document = JsonDocument.Parse(File.ReadAllText(stateFile));
				if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("auto", out var autoValue) &&
					(autoValue.ValueKind == JsonValueKind.True || autoValue.ValueKind == JsonValueKind.False) &&
					document.RootElement.TryGetProperty("lastCheck", out var timeValue) && timeValue.ValueKind == JsonValueKind.Number && timeValue.TryGetInt64(out var savedTime))
				{
					auto = autoValue.GetBoolean();
					lastCheck = savedTime;
				}
			}
			catch { }
		}

		/// <summary>古い作業ファイルを消し、必要なら一日一回の確認を始めます。</summary>
		public async Task startAsync()
		{
			try { if (Directory.Exists(updateDir)) Directory.Delete(updateDir, true); } catch { }
			if (auto && (host.now.ToUnixTimeMilliseconds() - lastCheck >= 24L * 60 * 60 * 1000 || lastCheck > host.now.ToUnixTimeMilliseconds()))
				await checkAsync(false);
		}

		/// <summary>更新確認を一つだけ実行し、実行中の呼び出しは同じ結果を待ちます。</summary>
		public Task checkAsync(bool manual)
		{
			if (runningCheck != null)
			{
				if (manual) runningManual = true;
				return runningCheck;
			}
			runningManual = manual;
			runningCheck = checkCoreAsync();
			return runningCheck;
		}

		private async Task checkCoreAsync()
		{
			try
			{
				await Task.Yield();
				string tag;
				string digest;
				bool hasAsset;
				using (var request = new HttpRequestMessage(HttpMethod.Get, Api))
				using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
				using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token))
				{
					if (!response.IsSuccessStatusCode) throw new HttpRequestException("Update check returned a non-success status.");
					using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
					if (document.RootElement.ValueKind != JsonValueKind.Object)
						throw new FormatException("Release response is not an object.");
					lastCheck = host.now.ToUnixTimeMilliseconds();
					SaveState();
					tag = document.RootElement.TryGetProperty("tag_name", out var tagValue) && tagValue.ValueKind == JsonValueKind.String ? tagValue.GetString() : null;
					if (!TryVersion(tag, out var latest) || !TryVersion(host.version, out var current) || Compare(latest, current) <= 0)
					{
						if (runningManual) host.tell("最新の版です。(" + host.version + ")");
						return;
					}
					digest = null;
					hasAsset = false;
					if (document.RootElement.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
					{
						string expectedName = "ReversiForm-Setup-" + tag + ".exe";
						foreach (var asset in assets.EnumerateArray())
						{
							if (asset.ValueKind != JsonValueKind.Object || !asset.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String || name.GetString() != expectedName || !asset.TryGetProperty("digest", out var hash) || hash.ValueKind != JsonValueKind.String) continue;
							string candidate = hash.GetString();
							if (!DigestPattern.IsMatch(candidate)) continue;
							digest = candidate.Substring(7);
							hasAsset = true;
							break;
						}
					}
				}
				if (host.installed && hasAsset)
				{
					if (!host.ask("新しい版 " + tag + " があります。(今の版は " + host.version + ")\n\nダウンロードして入れ替え、アプリを開き直します。対局は続きから遊べます。\n更新しますか？")) return;
					if (otherCopyOpen()) return;
					await downloadAndInstall(tag, digest);
				}
				else if (host.ask("新しい版 " + tag + " があります。(今の版は " + host.version + ")\n\nダウンロードページを開きますか？")) host.openPage(Repository + "/releases/tag/" + tag);
			}
			catch (Exception ex)
			{
				Console.WriteLine("ReversiUpdater : " + ex.Message);
				if (runningManual) host.tell("更新を確認できませんでした。");
			}
			finally
			{
				runningCheck = null;
				runningManual = false;
			}
		}

		private async Task downloadAndInstall(string tag, string digest)
		{
			string name = "ReversiForm-Setup-" + tag + ".exe";
			string path = Path.Combine(updateDir, name);
			try
			{
				if (Directory.Exists(updateDir)) Directory.Delete(updateDir, true);
				Directory.CreateDirectory(updateDir);
				using var request = new HttpRequestMessage(HttpMethod.Get, Repository + "/releases/download/" + tag + "/" + name);
				using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(30));
				using var idle = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
				idle.CancelAfter(idleLimit);
				using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, idle.Token);
				if (!response.IsSuccessStatusCode) throw new HttpRequestException("Installer download returned a non-success status.");
				long length = response.Content.Headers.ContentLength ?? 0;
				long copied = 0;
				double previous = -1;
				using (var input = await response.Content.ReadAsStreamAsync(idle.Token))
				using (var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
				{
					byte[] buffer = new byte[81920];
					int count;
					while (true)
					{
						idle.CancelAfter(idleLimit);
						count = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), idle.Token);
						if (count == 0) break;
						await output.WriteAsync(buffer.AsMemory(0, count), timeout.Token);
						copied += count;
						if (length > 0)
						{
							double value = Math.Min(1, (double)copied / length);
							if (Math.Floor(value * 100) != Math.Floor(previous * 100)) { host.progress(value); previous = value; }
						}
						else if (previous < 0) { host.progress(0); previous = 0; }
					}
				}
				// 検証対象をメモリー上の応答ではなく、Windowsが実行する保存済みファイルにします。
				using var file = File.OpenRead(path);
				byte[] actual = await SHA256.HashDataAsync(file, timeout.Token);
				if (!Convert.ToHexString(actual).Equals(digest, StringComparison.OrdinalIgnoreCase)) throw new CryptographicException("Installer digest did not match.");
				host.progress(-1);
				if (otherCopyOpen()) return;
				host.startInstaller(path, new[] { "/SILENT", "/NORESTART", "/NORESTARTAPPLICATIONS", "/UPDATE=1" });
				host.quit();
			}
			catch (Exception ex)
			{
				Console.WriteLine("ReversiUpdater : " + ex.Message);
				host.progress(-1);
				try { if (Directory.Exists(updateDir)) Directory.Delete(updateDir, true); } catch { }
				if (host.ask("更新できませんでした。\n\nダウンロードページを開きますか？")) host.openPage(Repository + "/releases/tag/" + tag);
			}
		}

		private bool otherCopyOpen()
		{
			if (!host.otherCopyOpen) return false;
			host.tell("アプリがほかにも開いています。このままでは更新できません。\n\nほかのウィンドウを閉じてから、設定の「今すぐ確認」で更新してください。");
			return true;
		}

		private static bool TryVersion(string value, out int[] parts)
		{
			parts = null;
			if (value == null) return false;
			Match match = VersionPattern.Match(value);
			if (!match.Success) return false;
			var parsed = new int[3];
			for (int i = 0; i < parsed.Length; i++) if (!int.TryParse(match.Groups[i + 1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out parsed[i])) return false;
			parts = parsed;
			return true;
		}

		private static int Compare(int[] left, int[] right)
		{
			for (int i = 0; i < 3; i++) { int result = left[i].CompareTo(right[i]); if (result != 0) return result; }
			return 0;
		}

		private void SaveState()
		{
			try
			{
				string folder = Path.GetDirectoryName(stateFile);
				if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
				string temporary = stateFile + ".tmp";
				File.WriteAllText(temporary, "{\"auto\":" + (auto ? "true" : "false") + ",\"lastCheck\":" + lastCheck.ToString(CultureInfo.InvariantCulture) + "}");
				File.Move(temporary, stateFile, true);
			}
			catch { }
		}

		/// <summary>自動確認の設定を返します。</summary>
		public bool getAuto() => auto;
		/// <summary>自動確認を設定し、次回確認時刻を保ったまま保存します。</summary>
		public void setAuto(bool value) { auto = value; SaveState(); }
	}
}
