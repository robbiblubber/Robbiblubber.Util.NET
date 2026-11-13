namespace Robbiblubber.Util.FileStorageAdapters.Shell.Commands;



/// <summary>Displays or changes the shell prompt.</summary>
public sealed class PromptCommand: IShellCommand
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // private static methods                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Prints the command usage to the specified writer.</summary>
    /// <param name="output">The writer to which the usage information is written.</param>
    private static void _PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: prompt [<template> | --default | -d]");
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IShellCommand                                                                                        //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <inheritdoc />
    public string Name
    {
        get { return "prompt"; }
    }


    /// <inheritdoc />
    public async Task ExecuteAsync(ShellContext context, string[] args, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        cancellationToken.ThrowIfCancellationRequested();

        if(args.Length == 0)
        {
            context.Output.WriteLine(context.PromptTemplate);
            return;
        }

        if(args.Length == 1 && args[0] is "-?" or "--help")
        {
            PrintHelp(context.Output);
            return;
        }

        if(args.Length == 1 && args[0] is "-d" or "--default")
        {
            await context.ResetPromptAsync(cancellationToken).ConfigureAwait(false);
            context.Output.WriteLine("Prompt reset to default.");
            return;
        }

        if(args[0].StartsWith("-", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Unknown option '{args[0]}'.");
        }

        await context.SetPromptAsync(string.Join(" ", args), cancellationToken).ConfigureAwait(false);
        context.Output.WriteLine("Prompt set.");
    }


    /// <inheritdoc />
    public void PrintHelp(TextWriter? output = null)
    {
        output ??= Console.Out;

        output.WriteLine("Displays or changes the shell prompt.");
        output.WriteLine();
        _PrintUsage(output);
        output.WriteLine();
        output.WriteLine("Arguments:");
        output.WriteLine("  template       Prompt template. Use quotes to preserve spaces.");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -d, --default  Resets the prompt to its default value.");
        output.WriteLine("  -?, --help     Displays this help.");
        output.WriteLine();
        output.WriteLine("Tokens:");
        output.WriteLine($"  {ShellContext.ATTACHMENT_PROMPT_TOKEN,-14} Current attachment name.");
        output.WriteLine($"  {ShellContext.CURRENT_DIRECTORY_PROMPT_TOKEN,-14} Current directory path.");
        output.WriteLine($"  {ShellContext.COMMAND_NUMBER_PROMPT_TOKEN,-14} Current command number.");
        output.WriteLine();
        output.WriteLine("Without arguments, the current prompt template is displayed.");
        output.WriteLine("The template is persisted and restored when the shell is started again.");
        output.WriteLine("A separating space is appended automatically if the template has none.");
        output.WriteLine();
        output.WriteLine("Examples:");
        output.WriteLine("  prompt \"<$a>::<$cur> [<$n>]> \"");
        output.WriteLine("  prompt \"rush[<$n>]> \"");
        output.WriteLine("  prompt --default");
    }
}
