namespace Robbiblubber.Util.LanguageModels;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Robbiblubber.Spellbook;



/// <summary>Converts a model configuration to and from the DDN file format.</summary>
internal static class _ModelSettingsFile
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Identifies a model configuration document.</summary>
	private const string _FORMAT = "robbiblubber.models";


	/// <summary>Version understood by applications that only support HTTP model providers.</summary>
	private const int _HTTP_VERSION = 1;


	/// <summary>Version that explicitly identifies GitHub Copilot as the selected provider.</summary>
	private const int _COPILOT_VERSION = 2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks for the legacy Windows DPAPI file header.</summary>
	/// <param name="snapshot">File contents.</param>
	/// <returns>Returns true for legacy DPAPI files.</returns>
	private static bool _IsDpapi(ReadOnlySpan<byte> snapshot)
	{
		return snapshot.StartsWith(new byte[] { 1, 0, 0, 0, 208, 140, 157, 223 });
	}


	/// <summary>Derives the same type of encryption key used for rqoon connection files.</summary>
	/// <param name="password">Configuration password.</param>
	/// <param name="salt">File-specific salt.</param>
	/// <returns>Returns a key that must be cleared after use.</returns>
	private static byte[] _Derive(string password, byte[] salt)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(password);
		try { return Argon2.DEFAULT.DeriveKey(bytes, salt); }
		finally { CryptographicOperations.ZeroMemory(bytes); }
	}


	/// <summary>Requests a password when opening an encrypted configuration.</summary>
	/// <param name="requestPassword">Optional password callback.</param>
	/// <returns>Returns the entered password.</returns>
	private static string _GetPassword(Func<string?>? requestPassword)
	{
		if(requestPassword == null) { throw new CryptographicException("A password is required for the model configuration."); }
		return requestPassword() ?? throw new OperationCanceledException();
	}


	/// <summary>Protects the API key for the current Windows user.</summary>
	/// <param name="value">API key.</param>
	/// <returns>Returns the protected key in DDN-safe form.</returns>
	private static string _ProtectApiKey(string value)
	{
		if(!OperatingSystem.IsWindows()) { throw new PlatformNotSupportedException("Set a configuration password to store an API key outside Windows."); }

		byte[] plain = Encoding.UTF8.GetBytes(value);
		try { return Convert.ToBase64String(ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser)); }
		finally { CryptographicOperations.ZeroMemory(plain); }
	}


	/// <summary>Restores an API key saved for the current Windows user.</summary>
	/// <param name="value">Protected key in DDN-safe form.</param>
	/// <returns>Returns the API key, or an empty string if it cannot be restored for this user.</returns>
	private static string _UnprotectApiKey(string value)
	{
		if(!OperatingSystem.IsWindows()) { return string.Empty; }

		byte[] plain;
		try { plain = ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser); }
		catch(CryptographicException) { return string.Empty; }
		catch(FormatException) { return string.Empty; }

		try { return Encoding.UTF8.GetString(plain); }
		finally { CryptographicOperations.ZeroMemory(plain); }
	}


	/// <summary>Reads model fields from a DDN content section.</summary>
	/// <param name="content">Plaintext or decrypted settings.</param>
	/// <param name="encrypted">Whether credentials were encrypted.</param>
	/// <param name="version">DDN format version.</param>
	/// <returns>Returns the decoded settings.</returns>
	private static ModelConfiguration _ReadContent(DdnElement content, bool encrypted, int version)
	{
		ModelConfiguration configuration = new();
		if(version == _COPILOT_VERSION)
		{
			if(content["provider"].Value != "github-copilot") { throw new InvalidDataException("Unknown model provider."); }
			configuration.Provider = ModelProvider.GITHUB_COPILOT;
		}
		else { configuration.UseOllama = content.Get("use-ollama", configuration.UseOllama); }
		configuration.OllamaAddress = content["ollama/address"].Value ?? configuration.OllamaAddress;
		configuration.OllamaModel = content["ollama/model"].Value ?? configuration.OllamaModel;
		configuration.ApiAddress = content["api/address"].Value ?? configuration.ApiAddress;
		configuration.ApiModel = content["api/model"].Value ?? configuration.ApiModel;
		configuration.CopilotModel = content["copilot/model"].Value ?? configuration.CopilotModel;
		configuration.CopilotAccount = content["copilot/account"].Value ?? configuration.CopilotAccount;
		if(encrypted) { configuration.ApiKey = content["api/key"].Value ?? configuration.ApiKey; }
		else if(content["api/key-dpapi"].Value is string protectedKey && protectedKey.Length > 0)
		{
			configuration.ApiKey = _UnprotectApiKey(protectedKey);
			configuration._StoredApiKeyUnavailable = configuration.ApiKey.Length == 0;
		}
		return configuration;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads protection metadata without deriving a password key.</summary>
	/// <param name="snapshot">File contents.</param>
	/// <returns>Returns true if a password is required.</returns>
	internal static bool _IsPasswordProtected(byte[] snapshot)
	{
		if(_ModelPassword._IsProtected(snapshot)) { return true; }
		if(_IsDpapi(snapshot)) { return false; }
		using MemoryStream stream = new(snapshot);
		DdnElement doc = Ddn.Open(stream);
		return doc["salt"].Exists || doc["data"].Exists;
	}


	/// <summary>Writes a replacement file and returns the bytes written.</summary>
	/// <param name="path">Target file path.</param>
	/// <param name="configuration">Settings to write.</param>
	/// <param name="password">Optional configuration password.</param>
	/// <returns>Returns the new on-disk snapshot.</returns>
	internal static byte[] _Write(string path, ModelConfiguration configuration, string? password)
	{
		byte[] snapshot = _Encode(configuration, password);
		string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			File.WriteAllBytes(temporary, snapshot);
			File.Move(temporary, path, true);
			return snapshot;
		}
		finally { File.Delete(temporary); }
	}


	/// <summary>Reads a DDN file or a configuration written in the previous binary format.</summary>
	/// <param name="snapshot">File contents.</param>
	/// <param name="requestPassword">Optional password callback.</param>
	/// <param name="encrypted">Whether the file required a password.</param>
	/// <returns>Returns the effective configuration.</returns>
	internal static ModelConfiguration _Decode(byte[] snapshot, Func<string?>? requestPassword, out bool encrypted)
	{
		// The earlier format was always binary (Windows DPAPI or a password header).
		if(_ModelPassword._IsProtected(snapshot) || _IsDpapi(snapshot))
		{
			encrypted = _ModelPassword._IsProtected(snapshot);
			byte[] legacy;
			if(encrypted) { legacy = _ModelPassword._Decrypt(snapshot, _GetPassword(requestPassword)); }
			else
			{
				if(!OperatingSystem.IsWindows()) { throw new PlatformNotSupportedException("This legacy configuration requires Windows."); }
				legacy = ProtectedData.Unprotect(snapshot, null, DataProtectionScope.CurrentUser);
			}
			try { return JsonSerializer.Deserialize<ModelConfiguration>(legacy) ?? throw new InvalidDataException("Invalid model configuration."); }
			finally { CryptographicOperations.ZeroMemory(legacy); }
		}

		using MemoryStream stream = new(snapshot);
		DdnElement doc = Ddn.Open(stream);
		int version = doc.Get("version", 0);
		if(doc["format"].Value != _FORMAT || version is not (_HTTP_VERSION or _COPILOT_VERSION))
		{
			throw new InvalidDataException("Unknown model configuration format.");
		}

		encrypted = doc["salt"].Exists || doc["data"].Exists;
		if(!encrypted)
		{
			if(!doc["content"].Exists) { throw new InvalidDataException("Model configuration has no content."); }
			return _ReadContent(doc["content"], false, version);
		}
		byte[] salt = Convert.FromBase64String(doc["salt"].Value ?? string.Empty);
		byte[] data = Convert.FromBase64String(doc["data"].Value ?? string.Empty);
		if(salt.Length != 16 || data.Length == 0) { throw new InvalidDataException("Invalid encrypted model configuration."); }

		byte[] key = _Derive(_GetPassword(requestPassword), salt);
		try
		{
			byte[] plain = AESGCM.Decrypt(data, key);
			try { return _ReadContent(Ddn.Create(Encoding.UTF8.GetString(plain)), true, version); }
			finally { CryptographicOperations.ZeroMemory(plain); }
		}
		finally { CryptographicOperations.ZeroMemory(key); }
	}


	/// <summary>Writes model settings as DDN with optional Spellbook encryption.</summary>
	/// <param name="configuration">Settings to write.</param>
	/// <param name="password">Optional configuration password.</param>
	/// <returns>Returns the UTF-8 bytes for the settings file.</returns>
	internal static byte[] _Encode(ModelConfiguration configuration, string? password)
	{
		DdnElement doc = Ddn.Create();
		doc.Set("format", _FORMAT);
		bool copilot = configuration.Provider == ModelProvider.GITHUB_COPILOT;
		doc.Set("version", copilot ? _COPILOT_VERSION : _HTTP_VERSION);

		DdnElement content = password == null ? doc.Element("content") : Ddn.Create();
		if(copilot) { content.Set("provider", "github-copilot"); }
		else { content.Set("use-ollama", configuration.UseOllama); }
		content.Set("ollama/address", configuration.OllamaAddress);
		content.Set("ollama/model", configuration.OllamaModel);
		content.Set("api/address", configuration.ApiAddress);
		content.Set("api/model", configuration.ApiModel);
		if(configuration.CopilotModel.Length > 0) { content.Set("copilot/model", configuration.CopilotModel); }
		if(configuration.CopilotAccount.Length > 0) { content.Set("copilot/account", configuration.CopilotAccount); }
		if(password != null)
		{
			content.Set("api/key", configuration.ApiKey);
			byte[] salt = RandomNumberGenerator.GetBytes(16);
			byte[] key = _Derive(password, salt);
			byte[] plain = Encoding.UTF8.GetBytes(content.ToString());
			try
			{
				doc.Set("salt", Convert.ToBase64String(salt));
				doc.Set("data", Convert.ToBase64String(AESGCM.Encrypt(plain, key)));
			}
			finally
			{
				CryptographicOperations.ZeroMemory(key);
				CryptographicOperations.ZeroMemory(plain);
			}
		}
		else if(!string.IsNullOrEmpty(configuration.ApiKey))
		{
			content.Set("api/key-dpapi", _ProtectApiKey(configuration.ApiKey));
		}

		return Encoding.UTF8.GetBytes(doc.ToString());
	}
}
