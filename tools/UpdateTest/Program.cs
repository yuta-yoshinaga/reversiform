using System;

internal static class Program
{
	[STAThread]
	private static int Main(string[] args)
	{
		if (args.Length != 4 || args[0] != "update")
		{
			Console.Error.WriteLine("usage: UpdateTest update <exe> <nextInstaller> <nextVersion>");
			return 1;
		}
		if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")))
		{
			Console.Error.WriteLine("update-test: this machine-wide certificate test runs only in CI");
			return 2;
		}
		try { UpdateTest.Run(args[1], args[2], args[3]); Console.WriteLine("update-test: ok"); return 0; }
		catch (Exception ex) { UpdateTest.SaveFailureScreen(); Console.Error.WriteLine("update-test: " + ex); return 1; }
	}
}
