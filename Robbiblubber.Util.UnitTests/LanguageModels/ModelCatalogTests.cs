namespace Robbiblubber.Util.UnitTests.LanguageModels;

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Robbiblubber.Util.LanguageModels;



/// <summary>This class tests the choice and the download of local models.</summary>
[TestFixture]
public sealed class ModelCatalogTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prepares a model with a server that has only the model <c>gemma3:4b</c>.</summary>
	/// <param name="model">Model to prepare.</param>
	/// <param name="answer">Lines the server sends for a download.</param>
	/// <returns>Returns the body of the download request, NULL if the model has not been downloaded.</returns>
	private static async Task<string?> _PrepareAsync(string model, string answer)
	{
		string? rval = null;
		int port;

		using(TcpListener probe = new(IPAddress.Loopback, 0))
		{
			probe.Start();
			port = ((IPEndPoint) probe.LocalEndpoint).Port;
		}

		using HttpListener server = new();
		server.Prefixes.Add($"http://127.0.0.1:{port}/");
		server.Start();
		Task serving = Task.Run(async () =>
		{
			try
			{
				while(true)
				{
					HttpListenerContext context = await server.GetContextAsync();
					bool isPull = (context.Request.Url!.AbsolutePath == "/api/pull");

					if(isPull) { rval = await new StreamReader(context.Request.InputStream).ReadToEndAsync(); }
					await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(isPull ? answer : """{"models":[{"name":"gemma3:4b"}]}"""));
					context.Response.Close();
				}
			}
			catch(Exception ex) when(ex is HttpListenerException or ObjectDisposedException) { /* the server has been stopped */ }
		});

		try { await new ModelConfiguration() { Provider = ModelProvider.OLLAMA, OllamaAddress = $"http://127.0.0.1:{port}/", OllamaModel = model }.PrepareAsync(null, null, CancellationToken.None); }
		finally
		{
			server.Stop();
			await serving;
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Installed models come first, and no model is listed twice.</summary>
	[Test]
	public void Choices_InstalledFirst_Unique()
	{
		string[] choices = _ModelCatalog._Choices(["translategemma:12b", "own"], ["own:latest", "gemma4"]);

		Assert.That(choices.Take(3), Is.EqualTo(new string[] { "translategemma:12b", "own", "gemma4" }));
		Assert.That(choices, Is.Unique);
		Assert.That(choices, Does.Contain("translategemma:4b").And.Contain("qwen3:8b"));
	}


	/// <summary>A missing model is downloaded.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Prepare_MissingModel_IsDownloaded()
	{
		string? request = await _PrepareAsync("translategemma:12b", "{\"status\":\"pulling manifest\"}\n{\"status\":\"pulling 1\",\"total\":2097152,\"completed\":1048576}\n{\"status\":\"success\"}\n");

		Assert.That(request, Does.Contain("translategemma:12b"));
	}


	/// <summary>An installed model is not downloaded again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Prepare_InstalledModel_IsNotDownloaded()
	{
		Assert.That(await _PrepareAsync("gemma3:4b", string.Empty), Is.Null);
	}


	/// <summary>The error of the server is reported if the model does not exist.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Prepare_UnknownModel_Fails()
	{
		IOException? error = await Assert.ThrowsAsync<IOException>(() => _PrepareAsync("nope", "{\"status\":\"pulling manifest\"}\n{\"error\":\"pull model manifest: file does not exist\"}\n"));

		Assert.That(error!.Message, Does.Contain("file does not exist"));
	}
}
