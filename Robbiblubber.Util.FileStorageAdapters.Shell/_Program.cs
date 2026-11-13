namespace Robbiblubber.Util.FileStorageAdapters.Shell;

using Robbiblubber.Spellbook;



/// <summary>This class defines the entry point of the application.</summary>
internal static class _Program
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // entry point                                                                                                      //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Entry point of the application.</summary>
    /// <param name="args">Command-line arguments.</param>
    static async Task Main(string[] args)
    {
        using CancellationTokenSource cancellation = new();

        Console.CancelKeyPress += (_, e) =>  { e.Cancel = true; cancellation.Cancel(); };

        if(args.Length == 1 && args[0] is "-?" or "--help")
        {
            Console.WriteLine("Usage: rush [script]");
            Console.WriteLine();
            Console.WriteLine("Without a script, rush starts an interactive shell.");
            Console.WriteLine("With a script, rush executes the local script and terminates.");
            return;
        }

        if(args.Length > 1)
        {
            Console.Error.WriteLine("Usage: rush [script]");
            Environment.ExitCode = 2;
            return;
        }

        if(args.Length == 0)
        {
            Console.WriteLine("rush");
            Console.WriteLine($"robbiblubber.org Universal Shell Version {VersionOp.ApplicationVersion.ToVersionString()}");
            Console.WriteLine();
        }

        try
        {
            using ShellContext context = new();
            ShellInterpreter interpreter = new(context);

            if(args.Length == 0)
            {
                await interpreter.RunAsync(cancellation.Token);
            }
            else { await interpreter.RunScriptAsync(args[0], cancellation.Token); }
        }
        catch(OperationCanceledException)
        {}
        catch(Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            Environment.ExitCode = 1;
        }
    }
}
