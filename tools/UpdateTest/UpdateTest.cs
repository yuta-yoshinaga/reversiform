using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Automation;
using ReversiForm;

/// <summary>
/// Lets the real installed app update itself, as a person would: with its own windows and its own requests.
/// Only the answers of GitHub are not real (FakeGitHub), so the app needs no switch for tests.
/// </summary>
internal static class UpdateTest
{
    private const string Yes = "6", No = "7"; // The ids that Windows gives to the buttons of a message box.

    private static string FileVersion(string exe) => FileVersionInfo.GetVersionInfo(exe).FileVersion?.Trim();
    private static void Assert(bool condition, string what) { if (!condition) throw new InvalidOperationException("update-test: failed: " + what); Console.WriteLine("update-test: ok: " + what); }
    private static void ConfigureLook() => typeof(Reversi).Assembly.GetType("ReversiForm.Program", true).GetMethod("ConfigureLook", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(null, null);

    // Windows and files come and go while the app works, so a failed look is only "not yet".
    private static T WaitFor<T>(Func<T> look, string what, int seconds = 60)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            try
            {
                var found = look();
                if (!EqualityComparer<T>.Default.Equals(found, default)) { Console.WriteLine("update-test: ok: " + what); return found; }
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or ElementNotEnabledException or COMException or IOException or UnauthorizedAccessException or InvalidOperationException) { }
            if (DateTime.UtcNow > until) throw new TimeoutException("update-test: waited too long for: " + what);
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(100);
        }
    }

    private static IEnumerable<AutomationElement> Elements(int pid, AutomationProperty property, object value) =>
        AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid)).Cast<AutomationElement>()
            .SelectMany(window => window.FindAll(TreeScope.Subtree, new PropertyCondition(property, value)).Cast<AutomationElement>());
    private static AutomationElement ById(int pid, string id) => Elements(pid, AutomationElement.AutomationIdProperty, id).FirstOrDefault();

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    // InvokePattern would wait here until the modal window that the button opens is closed again.
    private static void Click(int pid, string id) => WaitFor(() =>
    {
        const uint BM_CLICK = 0x00F5;
        var button = ById(pid, id);
        if (button == null || !button.Current.IsEnabled) return false;
        button.SetFocus(); // A person's click would bring the window to the front.
        return PostMessageW(new IntPtr(button.Current.NativeWindowHandle), BM_CLICK, IntPtr.Zero, IntPtr.Zero);
    }, "a click on " + id);

    private static void WaitForGame(int pid, string moves, string what) =>
        WaitFor(() => ById(pid, "movesTextBox") is { } box && ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).Current.Value == moves, what);

    private static TogglePattern AutoCheck(int pid) =>
        (TogglePattern)WaitFor(() => ById(pid, "checkBoxUpdateAuto"), "the choice to check at the start").GetCurrentPattern(TogglePattern.Pattern);

    /// <summary>Answers the message box with this text. The default button must be No, because Enter also places stones.</summary>
    private static void Answer(int pid, string text, string button)
    {
        var box = MessageBox(pid, text, $"a question with '{text}'");
        AutomationElement Button(string id) => box.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        WaitFor(() => Button(No).Current.HasKeyboardFocus, "No is the default answer");
        ((InvokePattern)Button(button).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    private static AutomationElement MessageBox(int pid, string text, string what) => WaitFor(() =>
        Elements(pid, AutomationElement.ClassNameProperty, "#32770").FirstOrDefault(dialog =>
            dialog.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>().Any(part => part.Current.Name.Contains(text, StringComparison.Ordinal))), what);

    private static Process Running(string exe) => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))
        .FirstOrDefault(process => string.Equals(process.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase));

    private static void SaveScreen()
    {
        try
        {
            Directory.CreateDirectory("artifacts/screen");
            var size = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Size;
            using var bitmap = new System.Drawing.Bitmap(size.Width, size.Height);
            using var graphics = System.Drawing.Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(0, 0, 0, 0, size);
            bitmap.Save("artifacts/screen/update-failure.png");
        }
        catch (Exception ex) { Console.Error.WriteLine("update-test: no picture of the screen: " + ex.Message); }
    }

    public static void SaveFailureScreen() => SaveScreen();

    /// <summary>Plays one move in this process. The installed app must go on with that game.</summary>
    private static string PlayAMove()
    {
        var window = new Reversi();
        window.Show();
        var processCmdKey = typeof(Reversi).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        void Send(System.Windows.Forms.Keys key, int count = 1) { for (int i = 0; i < count; i++) processCmdKey.Invoke(window, new object[] { new System.Windows.Forms.Message(), key }); }
        // The board is loaded after the window is shown, and keys do nothing before that.
        var squares = typeof(Reversi).GetField("drawText", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        WaitFor(() => squares.GetValue(window) is Array text && text.GetValue(2, 4) != null && window.m_ReversiPlay.mPlayLock == 0 && window.m_ReversiPlay.mResetPending == 0, "the board of a new game");
        Send(Keys.Up, 3); Send(Keys.Enter);
        WaitFor(() => window.Controls.Find("movesTextBox", true).Length > 0 && window.Controls.Find("movesTextBox", true)[0] is TextBox box && box.Text.StartsWith("1e3 2", StringComparison.Ordinal) && window.m_ReversiPlay.mPlayLock == 0 && window.m_ReversiPlay.mResetPending == 0, "the answers of the CPUs");
        string moves = ((TextBox)window.Controls.Find("movesTextBox", true)[0]).Text;
        window.Close();
        window.Dispose();
        return moves;
    }

    public static void Run(string exe, string nextInstaller, string nextVersion)
    {
        ConfigureLook();
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Y.Y Magic", "ReversiForm");
        var state = Path.Combine(data, "Update.json");
        if (Directory.Exists(data)) foreach (var file in Directory.GetFiles(data, "*.xml").Append(state)) File.Delete(file);
        var moves = PlayAMove();
        var oldVersion = FileVersion(exe);

        using var gitHub = new FakeGitHub(nextInstaller, nextVersion);
        using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadWrite);
        using var certificate = X509CertificateLoader.LoadCertificate(gitHub.Certificate.Export(X509ContentType.Cert));
        store.Add(certificate);
        try
        {
            var start = new ProcessStartInfo(exe) { UseShellExecute = false };
            start.Environment["HTTPS_PROXY"] = gitHub.ProxyUrl;
            using var old = Process.Start(start);
            var pid = old.Id;

            Answer(pid, nextVersion, No); // The check at the start.
            WaitForGame(pid, moves, "the installed app goes on with the saved game");
            Assert(File.Exists(state), "the time of the check is kept");

            Click(pid, "button2");
            var auto = AutoCheck(pid);
            Assert(auto.Current.ToggleState == ToggleState.On, "the check at the start is on");
            auto.Toggle();
            Click(pid, "buttonSave");
            WaitFor(() => File.ReadAllText(state).Contains("\"auto\":false", StringComparison.Ordinal), "the check at the start is turned off");
            Click(pid, "button2");
            Assert(AutoCheck(pid).Current.ToggleState == ToggleState.Off, "the settings show that it is off");

            gitHub.Corrupt = true;
            Click(pid, "buttonUpdateCheck");
            Answer(pid, nextVersion, Yes);
            Answer(pid, "更新できませんでした", No);
            Assert(!old.HasExited && FileVersion(exe) == oldVersion, "a changed installer is refused and the app goes on");

            gitHub.Corrupt = false;
            using var second = Process.Start(start);
            WaitForGame(second.Id, moves, "a second copy is open");
            // It covers the first copy, and only the window in front has the keyboard.
            second.Refresh();
            ((WindowPattern)AutomationElement.FromHandle(second.MainWindowHandle).GetCurrentPattern(WindowPattern.Pattern)).SetWindowVisualState(WindowVisualState.Minimized);
            Click(pid, "buttonUpdateCheck");
            Answer(pid, nextVersion, Yes);
            var blocked = MessageBox(pid, "ほかにも開いています", "the update is blocked while a second copy is open");
            ((WindowPattern)blocked.GetCurrentPattern(WindowPattern.Pattern)).Close();
            Assert(!old.HasExited && FileVersion(exe) == oldVersion, "the app stays open while a second copy would block the installer");
            second.Refresh();
            second.CloseMainWindow();
            WaitFor(() => second.HasExited, "the second copy closes");

            Click(pid, "buttonUpdateCheck");
            Answer(pid, nextVersion, Yes);
            WaitFor(() => old.HasExited, "the old app ends");
            WaitFor(() => FileVersion(exe) == nextVersion + ".0", "the installed app is replaced", 180);
            using var updated = WaitFor(() => Running(exe), "the new app starts by itself");
            WaitForGame(updated.Id, moves, "the new app goes on with the saved game");
            updated.Refresh();
            Assert(updated.CloseMainWindow(), "the new app is asked to close");
            WaitFor(() => updated.HasExited, "the new app closes");

            const string repository = "yuta-yoshinaga/reversiform/releases/";
            var expected = new[] { "https://api.github.com/repos/" + repository + "latest", $"https://github.com/{repository}download/{nextVersion}/ReversiForm-Setup-{nextVersion}.exe" };
            Assert(gitHub.Urls.Distinct().Order(StringComparer.Ordinal).SequenceEqual(expected), "the app asked only for the release and its installer");
            Assert(gitHub.Errors.Length == 0, "every request was answered");
        }
        catch
        {
            SaveScreen();
            Console.Error.WriteLine("update-test: requests: " + string.Join(" | ", gitHub.Urls.Concat(gitHub.Errors)));
            throw;
        }
        finally
        {
            store.Remove(certificate);
            try { Running(exe)?.Kill(true); } catch (Exception ex) { Console.Error.WriteLine("update-test: " + ex.Message); }
        }
    }
}
