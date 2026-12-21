namespace Robbiblubber.Util.LanguageModels.Cli;



/// <summary>This class contains the entry point of llmcfg.</summary>
internal static class _Program
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// entry point                                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The main entry point for the application.</summary>
	/// <param name="args">Command line arguments.</param>
	/// <returns>Returns the exit code: 0 for success, 1 if the configuration is not usable or the test failed, 2 for errors.</returns>
	private static async Task<int> Main(string[] args)
	{
		using CancellationTokenSource cancel = new();

		Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
		return await new _Shell(Console.Out, Console.Error, new _ConsoleInput()).RunAsync(args, cancel.Token);
	}
}
