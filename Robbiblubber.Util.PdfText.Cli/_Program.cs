namespace Robbiblubber.Util.PdfText.Cli;

using Robbiblubber.Util.ConsoleToolkit;



internal class _Program
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // entry point                                                                                                      //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>The main entry point for the application.</summary>
    /// <param name="args">Command-line arguments.</param>
    static async Task Main(string[] args)
    {
        if(args.Length != 2)
        {
            Console.WriteLine("Usage: xpdf <input.pdf> <output.txt>");
            return;
        }

        ConsoleSpinner cspin = new() { Interval = 150, Frames = ConsoleSpinner.LINE, SpinnerForegroundColor = ConsoleColor.Blue,
                                       Text = $"Processing {args[0]}...", TextForegroundColor = ConsoleColor.DarkGray };
        cspin.Start();
        using PdfTextExtractor x = new();
        PdfTextExtractor.Result result = await x.GetResultAsync(args[0]);
        await File.WriteAllTextAsync(args[1], result.Text);

        cspin.Start($"Processed {args[0]}.");

        Console.WriteLine($"Created output file: {args[1]}.");
    }
}
