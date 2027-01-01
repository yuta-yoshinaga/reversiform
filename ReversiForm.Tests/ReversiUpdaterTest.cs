using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ReversiForm;
using Xunit;

namespace ReversiForm.Tests
{
	/// <summary>What the app does with the answers of GitHub. Released apps depend on the literal names, addresses and arguments here.</summary>
	public sealed class ReversiUpdaterTest : IDisposable
	{
		private const string Api = "https://api.github.com/repos/yuta-yoshinaga/reversiform/releases/latest";
		private const string Page = "https://github.com/yuta-yoshinaga/reversiform/releases/";
		private const long Hour = 3_600_000;
		private static readonly DateTimeOffset Now = new DateTimeOffset(2027, 1, 10, 0, 0, 0, TimeSpan.Zero);
		private static readonly byte[] Installer = Enumerable.Range(0, 300_000).Select(i => (byte)(i % 251)).ToArray();
		private static readonly string Digest = "sha256:" + Convert.ToHexString(SHA256.HashData(Installer)).ToLowerInvariant();

		private readonly string root = Directory.CreateTempSubdirectory("updater-").FullName;
		private string StateFile => Path.Combine(root, "data", "Update.json");
		private string UpdateDir => Path.Combine(root, "temp", "ReversiForm-update");

		public void Dispose() => Directory.Delete(root, true);

		/// <summary>The person and Windows, with a record of what the updater asked of them.</summary>
		private sealed class Host : IReversiUpdateHost
		{
			public string version { get; set; } = "2.1.0";
			public bool installed { get; set; } = true;
			public DateTimeOffset now => Now;
			public Queue<bool> Answers = new Queue<bool>();
			public bool StartFails;
			/// <summary>One answer per question whether another copy of the app is open; no more answers mean no.</summary>
			public Queue<bool> Copies = new Queue<bool>();
			public bool otherCopyOpen => Copies.Count > 0 && Copies.Dequeue();
			public List<string> Questions = new List<string>();
			public List<string> Told = new List<string>();
			public List<string> Opened = new List<string>();
			public List<double> Progress = new List<double>();
			public List<(string Path, string[] Arguments, byte[] Content)> Started = new List<(string, string[], byte[])>();
			public int Quit;

			public bool ask(string message) { Questions.Add(message); return Answers.Count > 0 && Answers.Dequeue(); }
			public void tell(string message) => Told.Add(message);
			public void openPage(string url) => Opened.Add(url);
			public void progress(double value) => Progress.Add(value);
			public void startInstaller(string path, IReadOnlyList<string> arguments)
			{
				if (StartFails) throw new InvalidOperationException("blocked");
				Started.Add((path, arguments.ToArray(), File.ReadAllBytes(path)));
			}
			public void quit() => Quit++;
			public void AssertQuiet()
			{
				Assert.Empty(Questions); Assert.Empty(Told); Assert.Empty(Opened); Assert.Empty(Started); Assert.Equal(0, Quit);
			}
		}

		private sealed class GitHub : HttpMessageHandler
		{
			public Func<HttpResponseMessage> Release;
			public Func<HttpResponseMessage> Setup = () => new HttpResponseMessage { Content = new ByteArrayContent(Installer) };
			public List<string> Urls = new List<string>();
			public TaskCompletionSource Gate;

			protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
			{
				Urls.Add(request.RequestUri.AbsoluteUri);
				Assert.True(token.CanBeCanceled, "a request can end by a time limit");
				Assert.NotEmpty(request.Headers.UserAgent); // GitHub refuses a request without it.
				if (Gate != null) await Gate.Task;
				return request.RequestUri.AbsoluteUri == Api ? Release() : Setup();
			}
		}

		/// <summary>Sends the installer in pieces with a pause before each, and nothing more after some of them.</summary>
		private sealed class SlowStream : MemoryStream
		{
			private readonly int pause;
			private int pieces;
			public SlowStream(int pause, int pieces) : base(Installer) { this.pause = pause; this.pieces = pieces; }
			public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
			{
				await Task.Delay(pieces-- > 0 ? pause : Timeout.Infinite, token);
				return await base.ReadAsync(buffer.Slice(0, Math.Min(buffer.Length, 50_000)), token);
			}
		}

		private static Func<HttpResponseMessage> Reply(string body, HttpStatusCode status = HttpStatusCode.OK)
			=> () => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
		private static Func<HttpResponseMessage> Release(string tag, string name = null, string digest = null)
			=> Reply("{\"tag_name\":\"" + tag + "\",\"html_url\":\"https://evil.example/page\",\"assets\":[{\"name\":\"Other.zip\",\"digest\":null},{\"name\":\""
				+ (name ?? "ReversiForm-Setup-" + tag + ".exe") + "\",\"digest\":\"" + (digest ?? Digest) + "\",\"browser_download_url\":\"https://evil.example/setup.exe\"}]}");
		private ReversiUpdater Create(Host host, GitHub gitHub) => new ReversiUpdater(host, gitHub, StateFile, UpdateDir);
		private void WriteState(string text) { Directory.CreateDirectory(Path.GetDirectoryName(StateFile)); File.WriteAllText(StateFile, text); }
		private static string State(bool auto, long lastCheck) => "{\"auto\":" + (auto ? "true" : "false") + ",\"lastCheck\":" + lastCheck + "}";
		private static long NowMs => Now.ToUnixTimeMilliseconds();

		[Theory]
		[InlineData("2.1.0", "2.1.1", true)]
		[InlineData("2.1.0", "2.2.0", true)]
		[InlineData("2.1.0", "3.0.0", true)]
		[InlineData("2.9.0", "2.10.0", true)]
		[InlineData("2.1.9", "2.1.10", true)]
		[InlineData("2.1.0", "2.1.0", false)]
		[InlineData("2.1.0", "2.0.9", false)]
		[InlineData("2.10.0", "2.9.0", false)]
		[InlineData("3.0.0", "2.99.99", false)]
		[InlineData("2.1.0", "v2.2.0", false)]
		[InlineData("2.1.0", "2.2", false)]
		[InlineData("2.1.0", "2.2.0.0", false)]
		[InlineData("2.1.0", "2.2.0-beta", false)]
		[InlineData("2.1.0", "2.2.0\\n", false)]
		[InlineData("2.1.0", "../2.2.0", false)]
		[InlineData("2.1.0", "\uFF12.\uFF12.\uFF10", false)] // full-width digits
		[InlineData("2.1.0", "99999999999999999999.0.0", false)]
		[InlineData("2.1.0", "", false)]
		public async Task OnlyANewerVersionIsOffered(string current, string tag, bool newer)
		{
			var host = new Host { version = current };
			var gitHub = new GitHub { Release = Release(tag) };

			await Create(host, gitHub).startAsync();

			Assert.Equal(new[] { Api }, gitHub.Urls);
			if (!newer) { host.AssertQuiet(); return; }
			var question = Assert.Single(host.Questions);
			Assert.Contains(tag, question);
			Assert.Contains(current, question);
			Assert.Empty(host.Told); Assert.Empty(host.Opened); Assert.Empty(host.Started); Assert.Equal(0, host.Quit);
		}

		[Theory]
		[InlineData(null, true)]
		[InlineData("23 hours", false)]
		[InlineData("24 hours", true)]
		[InlineData("future", true)]
		[InlineData("off", false)]
		[InlineData("{\"auto\":", true)]
		[InlineData("null", true)]
		[InlineData("{\"auto\":\"no\",\"lastCheck\":0}", true)]
		public async Task TheAppChecksAtItsStartOnceADay(string state, bool checks)
		{
			if (state != null) WriteState(state switch
			{
				"23 hours" => State(true, NowMs - 23 * Hour),
				"24 hours" => State(true, NowMs - 24 * Hour),
				"future" => State(true, NowMs + Hour),
				"off" => State(false, 0),
				_ => state,
			});
			var host = new Host();
			var gitHub = new GitHub { Release = Release("2.1.0") };

			await Create(host, gitHub).startAsync();
			Assert.Equal(checks ? 1 : 0, gitHub.Urls.Count);
			host.AssertQuiet();

			// The next start on the same day asks nothing more.
			await Create(host, gitHub).startAsync();
			Assert.Equal(checks ? 1 : 0, gitHub.Urls.Count);
		}

		public static TheoryData<string> Failures => new TheoryData<string> { "offline", "limit", "missing", "html", "null", "array", "number" };
		private static Func<HttpResponseMessage> Failure(string name) => name switch
		{
			"offline" => () => throw new HttpRequestException("offline"),
			"limit" => Reply("{}", HttpStatusCode.Forbidden),
			"missing" => Reply("{}", HttpStatusCode.NotFound),
			"html" => Reply("<html>"),
			"null" => Reply("null"),
			"array" => Reply("[]"),
			_ => Reply("24"),
		};

		[Theory]
		[MemberData(nameof(Failures))]
		public async Task AFailedCheckIsSilentUnlessThePersonAskedForIt(string name)
		{
			var host = new Host();
			var gitHub = new GitHub { Release = Failure(name) };
			await Create(host, gitHub).startAsync();
			host.AssertQuiet();
			await Create(host, gitHub).startAsync();
			Assert.Equal(2, gitHub.Urls.Count); // The next start tries again.

			await Create(host, gitHub).checkAsync(true);
			Assert.Equal("更新を確認できませんでした。", Assert.Single(host.Told));
			Assert.Empty(host.Questions);
		}

		[Theory]
		[InlineData("{}")]
		[InlineData("{\"tag_name\":24}")]
		[InlineData("{\"tag_name\":null,\"assets\":7}")]
		public async Task AReleaseWithoutAUsableTagIsNotNew(string body)
		{
			var host = new Host();
			var updater = Create(host, new GitHub { Release = Reply(body) });
			await updater.startAsync();
			host.AssertQuiet();

			await updater.checkAsync(true);
			Assert.Contains("最新", Assert.Single(host.Told));
		}

		/// <summary>Runs everything at once, so a check ends before its caller has stored it.</summary>
		private sealed class AtOnce : SynchronizationContext
		{
			public override void Post(SendOrPostCallback d, object state) => d(state);
		}

		[Fact]
		public void ACheckThatEndsAtOnceDoesNotStopTheNextOne()
		{
			var host = new Host();
			var updater = Create(host, new GitHub { Release = Reply("{}") });
			var before = SynchronizationContext.Current;
			SynchronizationContext.SetSynchronizationContext(new AtOnce());
			try
			{
				Assert.True(updater.checkAsync(true).IsCompletedSuccessfully);
				Assert.True(updater.checkAsync(true).IsCompletedSuccessfully);
			}
			finally { SynchronizationContext.SetSynchronizationContext(before); }
			Assert.Equal(2, host.Told.Count);
		}

		[Fact]
		public async Task AskingWorksWhileTheCheckAtTheStartIsOff()
		{
			WriteState(State(false, NowMs));
			var host = new Host();
			var updater = Create(host, new GitHub { Release = Release("2.1.0") });

			await updater.checkAsync(true);

			Assert.Contains("最新", Assert.Single(host.Told));
			Assert.False(updater.getAuto());
		}

		[Fact]
		public async Task TheCheckAtTheStartCanBeTurnedOffAndOn()
		{
			var gitHub = new GitHub { Release = Release("2.1.0") };
			Assert.True(Create(new Host(), gitHub).getAuto());

			Create(new Host(), gitHub).setAuto(false);
			await Create(new Host(), gitHub).startAsync();
			Assert.False(Create(new Host(), gitHub).getAuto());
			Assert.Empty(gitHub.Urls);

			Create(new Host(), gitHub).setAuto(true);
			await Create(new Host(), gitHub).startAsync();
			Assert.Single(gitHub.Urls);

			// Turning it off and on again does not forget the last check.
			Create(new Host(), gitHub).setAuto(false);
			Create(new Host(), gitHub).setAuto(true);
			await Create(new Host(), gitHub).startAsync();
			Assert.Single(gitHub.Urls);
		}

		[Fact]
		public async Task TheUpdateIsDownloadedCheckedAndStartedThenTheAppEnds()
		{
			var host = new Host { Answers = new Queue<bool>(new[] { true }) };
			var gitHub = new GitHub { Release = Release("2.2.0") };

			await Create(host, gitHub).startAsync();

			Assert.Equal(new[] { Api, Page + "download/2.2.0/ReversiForm-Setup-2.2.0.exe" }, gitHub.Urls);
			var started = Assert.Single(host.Started);
			Assert.Equal(Path.Combine(UpdateDir, "ReversiForm-Setup-2.2.0.exe"), started.Path);
			Assert.Equal(new[] { "/SILENT", "/NORESTART", "/NORESTARTAPPLICATIONS", "/UPDATE=1" }, started.Arguments);
			Assert.Equal(Installer, started.Content);
			Assert.Equal(1, host.Quit);
			Assert.Empty(host.Told); Assert.Empty(host.Opened); Assert.Single(host.Questions);
			Assert.Equal(-1, host.Progress.Last());
			Assert.Contains(host.Progress, value => value > 0 && value <= 1);
			Assert.All(host.Progress.SkipLast(1), value => Assert.InRange(value, 0, 1));
		}

		[Fact]
		public async Task ADigestInCapitalLettersIsTheSame()
		{
			var host = new Host { Answers = new Queue<bool>(new[] { true }) };
			await Create(host, new GitHub { Release = Release("2.2.0", digest: "sha256:" + Digest.Substring(7).ToUpperInvariant()) }).startAsync();
			Assert.Single(host.Started);
		}

		[Theory]
		[InlineData("other", true)]
		[InlineData("short", true)]
		[InlineData("error page", false)]
		[InlineData("broken", true)]
		[InlineData("not started", true)]
		public async Task NothingIsInstalledAfterAFailureAndThePageIsOffered(string name, bool openPage)
		{
			var host = new Host { StartFails = name == "not started", Answers = new Queue<bool>(new[] { true, openPage }) };
			var gitHub = new GitHub { Release = Release("2.2.0") };
			if (name == "other") gitHub.Setup = () => new HttpResponseMessage { Content = new ByteArrayContent(new byte[Installer.Length]) };
			if (name == "short") gitHub.Setup = () => new HttpResponseMessage { Content = new ByteArrayContent(Installer, 0, 1000) };
			if (name == "error page") gitHub.Setup = () => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent(Installer) };
			if (name == "broken") gitHub.Setup = () => throw new HttpRequestException("reset");

			await Create(host, gitHub).startAsync();

			Assert.Empty(host.Started);
			Assert.Equal(0, host.Quit);
			Assert.Equal(2, host.Questions.Count);
			Assert.Contains("更新できませんでした", host.Questions[1]);
			Assert.Equal(openPage ? new[] { Page + "tag/2.2.0" } : Array.Empty<string>(), host.Opened);
			Assert.Equal(-1, host.Progress.Last());
			Assert.False(Directory.Exists(UpdateDir) && Directory.EnumerateFiles(UpdateDir).Any(), "the refused file is gone");
		}

		[Theory]
		[InlineData(0)]
		[InlineData(2)]
		public async Task ADownloadThatStopsWithoutAnErrorIsGivenUp(int pieces)
		{
			var host = new Host { Answers = new Queue<bool>(new[] { true, true }) };
			var gitHub = new GitHub { Release = Release("2.2.0"), Setup = () => new HttpResponseMessage { Content = new StreamContent(new SlowStream(0, pieces)) } };

			await new ReversiUpdater(host, gitHub, StateFile, UpdateDir, TimeSpan.FromMilliseconds(200)).startAsync().WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

			Assert.Empty(host.Started);
			Assert.Equal(0, host.Quit);
			Assert.Contains("更新できませんでした", host.Questions[1]);
			Assert.Equal(new[] { Page + "tag/2.2.0" }, host.Opened);
			Assert.Equal(-1, host.Progress.Last());
		}

		[Fact]
		public async Task ASlowDownloadThatGoesOnIsNotGivenUp()
		{
			// Seven reads of 300 ms take longer than the limit of 1.5 s, but no single one does.
			var host = new Host { Answers = new Queue<bool>(new[] { true }) };
			var gitHub = new GitHub { Release = Release("2.2.0"), Setup = () => new HttpResponseMessage { Content = new StreamContent(new SlowStream(300, 7)) } };

			await new ReversiUpdater(host, gitHub, StateFile, UpdateDir, TimeSpan.FromMilliseconds(1500)).startAsync();

			Assert.Equal(Installer, Assert.Single(host.Started).Content);
			Assert.Equal(1, host.Quit);
		}

		[Theory]
		[InlineData(true, false, 1)]
		[InlineData(false, true, 2)]
		public async Task TheAppStaysOpenWhileAnotherCopyWouldBlockTheInstaller(bool before, bool after, int requests)
		{
			var host = new Host { Answers = new Queue<bool>(new[] { true, true }), Copies = new Queue<bool>(new[] { before, after }) };
			var gitHub = new GitHub { Release = Release("2.2.0") };
			var updater = Create(host, gitHub);

			await updater.startAsync();

			Assert.Equal(requests, gitHub.Urls.Count);
			Assert.Empty(host.Started); Assert.Empty(host.Opened); Assert.Equal(0, host.Quit);
			Assert.Single(host.Questions);
			Assert.Contains("ほかにも開いています", Assert.Single(host.Told));
			if (after) Assert.Equal(-1, host.Progress.Last());

			// It works after the other copy is closed.
			host.Copies.Clear();
			await updater.checkAsync(true);
			Assert.Single(host.Started);
			Assert.Equal(1, host.Quit);
		}

		[Theory]
		[InlineData(null, "")]
		[InlineData(null, "sha512:00")]
		[InlineData(null, "sha256:00")]
		[InlineData(null, "newline")]
		[InlineData("Setup.exe", null)]
		[InlineData("zip copy", null)]
		public async Task OnlyThePageIsOfferedWhenTheAppCannotReplaceItself(string name, string digest)
		{
			foreach (var answer in new[] { true, false })
			{
				var host = new Host { installed = name != "zip copy", Answers = new Queue<bool>(new[] { answer }) };
				var gitHub = new GitHub { Release = Release("2.2.0", name == "zip copy" ? null : name, digest == "newline" ? Digest + "\\n" : digest) };

				await Create(host, gitHub).checkAsync(true);

				Assert.Equal(new[] { Api }, gitHub.Urls);
				Assert.Contains("ダウンロードページ", Assert.Single(host.Questions));
				Assert.Equal(answer ? new[] { Page + "tag/2.2.0" } : Array.Empty<string>(), host.Opened);
				Assert.Empty(host.Started); Assert.Empty(host.Told); Assert.Equal(0, host.Quit);
			}
		}

		[Fact]
		public async Task OneCheckRunsAtATimeAndItAnswersThePersonWhoAskedMeanwhile()
		{
			var host = new Host();
			var gitHub = new GitHub { Release = Release("2.1.0"), Gate = new TaskCompletionSource() };
			var updater = Create(host, gitHub);

			var checks = new[] { updater.startAsync(), updater.checkAsync(true), updater.checkAsync(true) };
			gitHub.Gate.SetResult();
			await Task.WhenAll(checks);
			Assert.Single(gitHub.Urls);
			Assert.Contains("最新", Assert.Single(host.Told));

			// A later check works again and is not taken for one that a person asked for.
			await updater.checkAsync(false);
			Assert.Equal(2, gitHub.Urls.Count);
			Assert.Single(host.Told);
		}

		[Fact]
		public async Task TheInstallerOfTheLastUpdateIsRemovedAtTheNextStart()
		{
			var host = new Host { Answers = new Queue<bool>(new[] { true }) };
			var gitHub = new GitHub { Release = Release("2.2.0") };
			await Create(host, gitHub).startAsync();
			Assert.True(File.Exists(host.Started[0].Path));

			await Create(host, gitHub).startAsync();
			Assert.False(Directory.Exists(UpdateDir));
		}

		[Fact]
		public async Task AStateThatCannotBeSavedDoesNotStopTheCheck()
		{
			Directory.CreateDirectory(StateFile); // A folder in the place of the file.
			var host = new Host();
			var updater = Create(host, new GitHub { Release = Release("2.2.0") });
			await updater.startAsync();
			Assert.Single(host.Questions);
			updater.setAuto(false);
		}
	}
}
