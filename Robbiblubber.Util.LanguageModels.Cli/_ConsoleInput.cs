namespace Robbiblubber.Util.LanguageModels.Cli;

using System.Diagnostics;
using System.Text;



/// <summary>This class reads secrets from the console and opens the default browser.</summary>
internal sealed class _ConsoleInput: _IInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] _IInput                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool IsInteractive
	{
		get { return !Console.IsInputRedirected; }
	}


	/// <inheritdoc/>
	public string? ReadSecret(string prompt)
	{
		StringBuilder rval = new();
		ConsoleKeyInfo key;

		Console.Error.Write(prompt);
		while(true)
		{
			key = Console.ReadKey(true);
			if(key.Key == ConsoleKey.Enter) { break; }
			if(key.Key == ConsoleKey.Escape) { Console.Error.WriteLine(); return null; }
			if(key.Key == ConsoleKey.Backspace) { if(rval.Length > 0) { rval.Length--; } continue; }
			if(!char.IsControl(key.KeyChar)) { rval.Append(key.KeyChar); }
		}
		Console.Error.WriteLine();
		return rval.ToString();
	}


	/// <inheritdoc/>
	public string? ReadLine()
	{
		return Console.In.ReadLine();
	}


	/// <inheritdoc/>
	public void OpenBrowser(Uri url)
	{
		try { Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
		catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException) {}
	}
}
