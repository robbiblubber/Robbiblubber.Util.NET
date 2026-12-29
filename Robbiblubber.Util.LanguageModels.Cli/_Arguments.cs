namespace Robbiblubber.Util.LanguageModels.Cli;



/// <summary>This class parses the command line: a command, options with and without values, and positional arguments.</summary>
internal sealed class _Arguments
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options that take a value, by long name.</summary>
	private static readonly string[] _VALUE_OPTIONS = ["tool", "file", "provider", "address", "account", "model", "key"];

	/// <summary>Short option names.</summary>
	private static readonly Dictionary<string, string> _SHORT = new(StringComparer.Ordinal)
	{
		{ "-t", "tool" }, { "-f", "file" }, { "-p", "provider" }, { "-a", "address" }, { "-m", "model" }, { "-k", "key" }, { "-h", "help" }, { "-y", "yes" }
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options by long name; switches have an empty value.</summary>
	private readonly Dictionary<string, string> _Options = new(StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="args">Command line arguments.</param>
	/// <exception cref="_UsageException">Thrown when an option is unknown, repeated or has no value.</exception>
	internal _Arguments(IReadOnlyList<string> args)
	{
		for(int i = 0; i < args.Count; i++)
		{
			string arg = args[i];
			string name;
			string? value = null;

			if(!arg.StartsWith('-') || (arg == "-"))
			{
				if(Command is null) { Command = arg.ToLowerInvariant(); } else { Positional.Add(arg); }
				continue;
			}

			if(arg.StartsWith("--", StringComparison.Ordinal))
			{
				name = arg[2..];
				if(name.Contains('='))
				{
					value = name[(name.IndexOf('=') + 1)..];
					name = name[..name.IndexOf('=')];
				}
			}
			else if(!_SHORT.TryGetValue(arg, out name!)) { throw new _UsageException($"Unknown option {arg}."); }

			if(_VALUE_OPTIONS.Contains(name))
			{
				if(value is null)
				{
					if(i + 1 >= args.Count) { throw new _UsageException($"Option --{name} needs a value."); }
					value = args[++i];
				}
			}
			else if(value is not null) { throw new _UsageException($"Option --{name} takes no value."); }

			if(!_Options.TryAdd(name, value ?? string.Empty)) { throw new _UsageException($"Option --{name} is given twice."); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the command in lower case, NULL if none is given.</summary>
	internal string? Command
	{
		get;
		private set;
	}


	/// <summary>Gets the positional arguments after the command.</summary>
	internal List<string> Positional
	{
		get;
	} = [];


	/// <summary>Gets the names of the given options.</summary>
	internal IEnumerable<string> Names
	{
		get { return _Options.Keys; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the value of an option.</summary>
	/// <param name="name">Long option name.</param>
	/// <returns>Returns the value, NULL if the option is not given.</returns>
	internal string? Get(string name)
	{
		return (_Options.TryGetValue(name, out string? rval) ? rval : null);
	}


	/// <summary>Returns if an option is given.</summary>
	/// <param name="name">Long option name.</param>
	/// <returns>Returns TRUE if the option is given, otherwise returns FALSE.</returns>
	internal bool Has(string name)
	{
		return _Options.ContainsKey(name);
	}


	/// <summary>Checks that only the allowed options are given.</summary>
	/// <param name="allowed">Allowed long option names.</param>
	/// <exception cref="_UsageException">Thrown when another option is given.</exception>
	internal void Allow(params string[] allowed)
	{
		string? other = _Options.Keys.FirstOrDefault(m => !allowed.Contains(m));

		if(other is not null) { throw new _UsageException($"Option --{other} is not valid for \"{Command}\"."); }
	}
}
