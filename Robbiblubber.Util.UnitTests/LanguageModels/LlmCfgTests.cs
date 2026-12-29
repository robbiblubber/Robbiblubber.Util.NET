namespace Robbiblubber.Util.UnitTests.LanguageModels;

using NUnit.Framework;

using Robbiblubber.Util.LanguageModels;
using Robbiblubber.Util.LanguageModels.Cli;



/// <summary>This class tests the llmcfg command line tool without contacting a provider.</summary>
[TestFixture]
public class LlmCfgTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Directory = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the shared settings file of the tests.</summary>
	private string _Shared
	{
		get { return Path.Combine(_Directory, "shared.dat"); }
	}


	/// <summary>Gets the application settings file of the tests.</summary>
	private string _App
	{
		get { return Path.Combine(_Directory, "app.dat"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs llmcfg.</summary>
	/// <param name="input">Input, NULL for a non-interactive input without answers.</param>
	/// <param name="args">Arguments.</param>
	/// <returns>Returns the exit code and the output.</returns>
	private (int Code, string Out, string Error) _Run(_FakeInput? input, params string[] args)
	{
		StringWriter output = new();
		StringWriter error = new();
		int code = new _Shell(output, error, input ?? new _FakeInput(false), _Shared).RunAsync(args).GetAwaiter().GetResult();

		return (code, output.ToString(), error.ToString());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the temporary directory.</summary>
	[SetUp]
	public void SetUp()
	{
		_Directory = Path.Combine(Path.GetTempPath(), "llmcfg-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Directory);
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDown()
	{
		Directory.Delete(_Directory, true);
	}


	/// <summary>Tests help and usage errors.</summary>
	[Test]
	public void Usage()
	{
		Assert.That(_Run(null, "help").Out, Does.Contain("Usage: llmcfg"));
		Assert.That(_Run(null, "--tool", "a", "--file", "b").Error, Does.Contain("either --tool or --file"));
		Assert.That(_Run(null, "frobnicate").Code, Is.EqualTo(2));
		Assert.That(_Run(null, "set").Error, Does.Contain("at least one setting"));
		Assert.That(_Run(null, "set", "--provider", "skynet").Error, Does.Contain("Unknown provider"));
		Assert.That(_Run(null, "show", "--model", "x").Error, Does.Contain("not valid for \"show\""));
		Assert.That(_Run(null, "--tool", "../x", "show").Code, Is.EqualTo(2));
		Assert.That(_Run(null, "--model").Error, Does.Contain("needs a value"));
	}


	/// <summary>Tests the tool file names.</summary>
	[Test]
	public void ToolFiles()
	{
		string file = ModelConfiguration.GetToolFile("DocW");

		Assert.That(Path.GetFileName(file), Is.EqualTo("docw.dat"));
		Assert.That(Path.GetFileName(Path.GetDirectoryName(file)), Is.EqualTo("tools"));
		Assert.That(Path.GetDirectoryName(Path.GetDirectoryName(file)), Is.EqualTo(Path.GetDirectoryName(ModelConfiguration._SharedFile)));
		Assert.Throws<ArgumentException>(() => ModelConfiguration.GetToolFile("a/b"));
		Assert.Throws<ArgumentException>(() => ModelConfiguration.GetToolFile(".x"));
		Assert.That(_Run(null, "--tool", "docw", "path").Out.Trim(), Is.EqualTo(file));
	}


	/// <summary>Tests setting and showing the shared settings.</summary>
	[Test]
	public void SetAndShow()
	{
		(int code, string output, _) = _Run(null, "set", "--provider", "ollama", "--model=gemma3:1b");

		Assert.That(code, Is.EqualTo(0));
		Assert.That(File.Exists(_Shared), Is.True);
		Assert.That(output, Does.Contain("Saved the shared settings"));

		output = _Run(null, "show").Out;
		Assert.That(output, Does.Contain("Provider  Ollama").And.Contain("Model     gemma3:1b").And.Contain("Status    ready"));
		Assert.That(new ModelConfigurationFile(_Shared, false).Read().OllamaModel, Is.EqualTo("gemma3:1b"));

		Assert.That(_Run(null, "set", "--provider", "copilot", "--address", "https://x/").Error, Does.Contain("no address"));
		Assert.That(_Run(null, "set", "--provider", "copilot").Error, Does.Contain("model name is required"));
	}


	/// <summary>Tests selecting a Copilot account.</summary>
	[Test]
	public void CopilotAccount()
	{
		Assert.That(_Run(null, "set", "--provider", "copilot", "--model", "gpt-5").Out, Does.Contain("Account   default"));
		Assert.That(_Run(null, "set", "--account", "octocat").Out, Does.Contain("Account   octocat"));
		Assert.That(new ModelConfigurationFile(_Shared, false).Read().CopilotAccount, Is.EqualTo("octocat"));

		Assert.That(_Run(null, "set", "--account", "").Out, Does.Contain("Account   default"));
		Assert.That(new ModelConfigurationFile(_Shared, false).Read().CopilotAccount, Is.Empty);
		Assert.That(_Run(null, "set", "--provider", "ollama", "--account", "octocat").Error, Does.Contain("Only GitHub Copilot has accounts"));
	}


	/// <summary>Tests that application files fall back to the shared settings and start from them.</summary>
	[Test]
	public void Fallback()
	{
		(int Code, string Out, string Error) result;
		ModelConfiguration app;

		Assert.That(_Run(null, "--file", _App, "show").Out, Does.Contain("(not present)").And.Contain("not configured"));
		Assert.That(_Run(null, "set", "-p", "openai", "-a", "https://models.example/v1/", "-m", "shared-model").Code, Is.EqualTo(0));

		result = _Run(null, "--file", _App, "show");
		Assert.That(result.Out, Does.Contain("Uses      shared settings").And.Contain("Model     shared-model"));
		Assert.That(result.Code, Is.EqualTo(0));

		Assert.That(_Run(null, "-f", _App, "set", "--model", "app-model").Code, Is.EqualTo(0));
		app = new ModelConfigurationFile(_App, false).Read();
		Assert.That(app.Provider, Is.EqualTo(ModelProvider.OPENAI_COMPATIBLE));
		Assert.That(app.ApiAddress, Is.EqualTo("https://models.example/v1/"));
		Assert.That(app.ApiModel, Is.EqualTo("app-model"));
		Assert.That(new ModelConfigurationFile(_Shared, false).Read().ApiModel, Is.EqualTo("shared-model"));

		Assert.That(_Run(null, "-f", _App, "reset").Out, Does.Contain("The shared settings apply now"));
		Assert.That(File.Exists(_App), Is.False);
		Assert.That(_Run(null, "reset").Error, Does.Contain("--yes"));
		Assert.That(_Run(null, "reset", "-y").Code, Is.EqualTo(0));
		Assert.That(File.Exists(_Shared), Is.False);
	}


	/// <summary>Tests password protection and API keys.</summary>
	[Test]
	public void PasswordAndKey()
	{
		_FakeInput input = new(true, "secret", "secret", "secret");
		(int Code, string Out, string Error) result;

		result = _Run(input, "set", "-p", "openai", "-a", "https://models.example/v1/", "-m", "m1", "--key", "-", "--password");
		Assert.That(result.Code, Is.EqualTo(0), result.Error);
		Assert.That(input.Prompts, Is.EqualTo(new[] { "API key: ", "New password: ", "Repeat the password: " }));
		Assert.That(new ModelConfigurationFile(_Shared, false).IsPasswordProtected, Is.True);

		Assert.That(_Run(new _FakeInput(true, "secret"), "show").Out, Does.Contain("API key   set").And.Contain("password-protected"));
		Assert.That(_Run(new _FakeInput(true, "wrong"), "show").Error, Does.Contain("password is wrong"));
		Assert.That(_Run(null, "show").Error, Does.Contain("LLMCFG_PASSWORD"));

		result = _Run(new _FakeInput(true, "secret"), "set", "--model", "m2");
		Assert.That(result.Code, Is.EqualTo(0), result.Error);
		Assert.That(new ModelConfigurationFile(_Shared, false).Read("secret").ApiModel, Is.EqualTo("m2"));
		Assert.That(new ModelConfigurationFile(_Shared, false).Read("secret").ApiKey, Is.EqualTo("secret"));

		Assert.That(_Run(new _FakeInput(true, "secret"), "set", "--no-key", "--no-password").Code, Is.EqualTo(0));
		Assert.That(new ModelConfigurationFile(_Shared, false).IsPasswordProtected, Is.False);

		result = _Run(new _FakeInput(false, "piped-key"), "set", "--key", "-");
		if(OperatingSystem.IsWindows()) { Assert.That(result.Code, Is.EqualTo(0)); }
		else { Assert.That(result.Error, Does.Contain("Add --password")); }
	}
}
