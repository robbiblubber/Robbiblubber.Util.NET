namespace Robbiblubber.Util.LanguageModels.Controls;

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;

using Robbiblubber.Util.LocalOllama;

using Robbiblubber.Spellbook.Controls;
using System.Runtime.Versioning;



/// <summary>This class edits a draft language model configuration.</summary>
[SupportedOSPlatform("windows")]
public sealed class ModelSettingsWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves captions using the host application's language tables.</summary>
	private readonly Func<string, string, string>? _LookUp;


	/// <summary>Editable snapshot of the common settings.</summary>
	private ModelConfiguration _Configuration = new();


	/// <summary>Provider selector.</summary>
	private readonly ComboBox _CboProvider = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Endpoint label.</summary>
	private readonly Label _LabelEndpoint = new();

	/// <summary>Endpoint field.</summary>
	private readonly TextBox _TextEndpoint = new();


	/// <summary>Credential label.</summary>
	private readonly Label _LabelKey = new() { AutoSize = true };


	/// <summary>Masked credential field.</summary>
	private readonly TextBox _TextKey = new() { UseSystemPasswordChar = true };

	/// <summary>Starts the Copilot browser authorization.</summary>
	private readonly LinkLabel _LinkCopilot = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(5, 9, 3, 5) };

	/// <summary>Account label.</summary>
	private readonly Label _LabelAccount = new();

	/// <summary>Copilot accounts that are signed in.</summary>
	private readonly ComboBox _CboAccount = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Current Copilot account, or null until signed in.</summary>
	private string? _CopilotLogin;

	/// <summary>Editable model list.</summary>
	private readonly ThemedComboBox _CboModel = new() { DropDownStyle = ThemedComboBoxStyle.COMBO };


	/// <summary>Installed model keys at the current endpoint, or null before discovery.</summary>
	private HashSet<string>? _Installed;


	/// <summary>Sends a fixed test message to the selected model.</summary>
	private readonly Button _ButtonTest = new() { AutoSize = true };


	/// <summary>Accept action.</summary>
	private readonly Button _ButtonOK = new() { AutoSize = true };


	/// <summary>Close or stop action.</summary>
	private readonly Button _ButtonCancel = new() { AutoSize = true };


	/// <summary>Status of the current operation.</summary>
	private readonly Label _LabelStatus = new() { Dock = DockStyle.Fill, Margin = new Padding(3, 11, 3, 3), AutoEllipsis = true };


	/// <summary>Cancellation source while an operation is active.</summary>
	private CancellationTokenSource? _Operation;


	/// <summary>Indicates that the status text belongs to the last model test.</summary>
	private bool _ShowingTestStatus;


	/// <summary>Suppresses edit notifications while showing another profile.</summary>
	private bool _Loading;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the model editor for a copy of the supplied configuration.</summary>
	/// <param name="configuration">Configuration to edit.</param>
	/// <param name="lookUp">Optional localization function accepting a symbol and its English fallback.</param>
	public ModelSettingsWindow(ModelConfiguration configuration, Func<string, string, string>? lookUp = null)
	{
		ArgumentNullException.ThrowIfNull(configuration);
		_Configuration = configuration._Copy();
		_LookUp = lookUp;

		Text = _T("title", "Language model settings");
		StartPosition = FormStartPosition.CenterParent;
		MinimizeBox = MaximizeBox = ShowInTaskbar = false;
		AutoScaleDimensions = new SizeF(96, 96);
		AutoScaleMode = AutoScaleMode.Dpi;
		ClientSize = new Size(600, 260);
		MinimumSize = SizeFromClientSize(new Size(575, 250));
		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 8 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		for(int i = 0; i < 6; i++) { layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); }
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		Controls.Add(layout);

		_CboProvider.Items.AddRange([_T("local", "Ollama"), _T("remote", "OpenAI-compatible API"), _T("copilot", "GitHub Copilot")]);
		_AddRow(layout, 0, new Label(), _T("provider", "Provider"), _CboProvider);
		_AddRow(layout, 1, _LabelEndpoint, _T("endpoint", "Base address"), _TextEndpoint);
		_AddRow(layout, 2, _LabelKey, _T("key", "API key (optional)"), _TextKey);
		_LinkCopilot.Text = _T("copilot.signin", "Sign in with GitHub…");
		_AddRow(layout, 3, _LabelAccount, _T("copilot.user", "Account"), _CboAccount);
		layout.Controls.Add(_LinkCopilot, 1, 4);
		_AddRow(layout, 5, new Label(), _T("model", "Model"), _CboModel);

		layout.Controls.Add(_LabelStatus, 0, 6);
		layout.SetColumnSpan(_LabelStatus, 2);

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
		_ButtonOK.Text = _T("ok", "OK");
		_ButtonCancel.Text = _T("cancel", "Cancel");
		_ButtonTest.Text = _T("test", "Test Model");
		buttons.Controls.AddRange([_ButtonCancel, _ButtonOK, _ButtonTest]);
		layout.Controls.Add(buttons, 0, 7);
		layout.SetColumnSpan(buttons, 2);
		AcceptButton = _ButtonOK;
		CancelButton = _ButtonCancel;
		_ButtonCancel.DialogResult = DialogResult.None;

		Shown += _Window_Shown;
		_CboModel.DropDown += _CboModel_DropDown;
		_CboModel.TextChanged += _CboModel_TextChanged;
		_CboProvider.SelectedIndexChanged += _CboProvider_SelectedIndexChanged;
		_CboAccount.SelectedIndexChanged += _CboAccount_SelectedIndexChanged;
		_TextEndpoint.TextChanged += _TextEndpoint_TextChanged;
		_TextKey.TextChanged += _TextKey_TextChanged;
		_LinkCopilot.LinkClicked += _LinkCopilot_LinkClicked;
		_ButtonOK.Click += _ButtonOK_Click;
		_ButtonTest.Click += _ButtonTest_Click;
		_ButtonCancel.Click += _ButtonCancel_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a labelled input to the dialog.</summary>
	/// <param name="layout">Parent layout.</param>
	/// <param name="row">Row index.</param>
	/// <param name="label">Field label.</param>
	/// <param name="caption">Localized caption.</param>
	/// <param name="field">Input control.</param>
	private static void _AddRow(TableLayoutPanel layout, int row, Label label, string caption, Control field)
	{
		label.Text = caption;
		label.AutoSize = true;
		label.Anchor = AnchorStyles.Left;
		field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
		field.Margin = new Padding(5, 5, 3, 5);
		layout.Controls.Add(label, 0, row);
		layout.Controls.Add(field, 1, row);
	}



	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the accepted settings after the dialog returns OK.</summary>
	public ModelConfiguration? Configuration { get; private set; }




	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the password dialog for setting or verifying a password.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="file">File name shown to the user.</param>
	/// <param name="lookUp">Optional localization callback.</param>
	/// <param name="unlock">Optional asynchronous password verifier. Null to set a new password.</param>
	/// <returns>Returns the password, or null if the prompt was cancelled.</returns>
	public static string? RequestPassword(Form owner, string file, Func<string, string, string>? lookUp = null,
										  Func<string, Task<bool>>? unlock = null)
	{
		using _ModelPasswordWindow window = new(file, lookUp, unlock);
		return window.ShowDialog(owner) == DialogResult.OK ? window._Password : null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves a localized caption.</summary>
	/// <param name="key">Resource name.</param>
	/// <param name="fallback">English caption.</param>
	/// <returns>Returns the caption.</returns>
	private string _T(string key, string fallback)
	{
		return _LookUp?.Invoke("llm:" + key, fallback) ?? fallback;
	}


	/// <summary>Reads the current provider fields into the editable copy.</summary>
	private void _ReadFields()
	{
		switch(_Configuration.Provider)
		{
			case ModelProvider.OLLAMA:
				_Configuration.OllamaAddress = _TextEndpoint.Text.Trim();
				_Configuration.OllamaModel = _CboModel.Text.Trim();
				break;
			case ModelProvider.OPENAI_COMPATIBLE:
				_Configuration.ApiAddress = _TextEndpoint.Text.Trim();
				_Configuration.ApiModel = _CboModel.Text.Trim();
				_Configuration.ApiKey = _TextKey.Text.Trim();
				break;
			case ModelProvider.GITHUB_COPILOT:
				_Configuration.CopilotModel = _CboModel.Text.Trim();
				break;
		}
	}


	/// <summary>Shows the selected provider and its retained settings.</summary>
	private void _ShowProfile()
	{
		_Loading = true;
		bool copilot = _Configuration.Provider == ModelProvider.GITHUB_COPILOT;
		bool http = _Configuration.Provider == ModelProvider.OPENAI_COMPATIBLE;
		_TextEndpoint.Text = copilot ? string.Empty : _Configuration.UseOllama ? _Configuration.OllamaAddress : _Configuration.ApiAddress;
		_TextKey.Text = http ? _Configuration.ApiKey : string.Empty;
		_LabelEndpoint.Visible = _TextEndpoint.Visible = !copilot;
		_LabelKey.Visible = _TextKey.Visible = http;
		_CopilotLogin = null;
		_ShowAccounts([]);
		_ResetChoices();
		_CboModel.Text = _Configuration.Model;
		_UpdateCredentials();
		_Loading = false;
	}


	/// <summary>Shows whether the selected endpoint needs an API key.</summary>
	/// <returns>Returns true if the public OpenAI API is missing its key.</returns>
	private bool _NeedsOpenAIKey()
	{
		return _Configuration.Provider == ModelProvider.OPENAI_COMPATIBLE &&
			   _ModelTest._IsOpenAI(_TextEndpoint.Text.Trim()) && string.IsNullOrWhiteSpace(_TextKey.Text);
	}


	/// <summary>Updates the credential label and the status for the current endpoint.</summary>
	private void _UpdateCredentials()
	{
		_ShowingTestStatus = false;
		bool copilot = _Configuration.Provider == ModelProvider.GITHUB_COPILOT;
		_LinkCopilot.Text = ((_CboAccount.Items.Count > 0) ? _T("copilot.other", "Sign in with another account…") : _T("copilot.signin", "Sign in with GitHub…"));
		_LinkCopilot.Visible = copilot;
		_LabelAccount.Visible = _CboAccount.Visible = copilot && (_CboAccount.Items.Count > 0);
		if(copilot)
		{
			_LabelStatus.Text = _CopilotLogin switch
			{
				null when(_Configuration.CopilotAccount.Length > 0) =>
					_T("copilot.missing", "The account $USER is not signed in. Select another account or sign in.").Replace("$USER", _Configuration.CopilotAccount),
				null => _T("copilot.required", "Sign in with GitHub to load the Copilot models available to your account."),
				"" => _T("copilot.connected", "Signed in to GitHub Copilot."),
				_ => _T("copilot.account", "Signed in to GitHub Copilot as $USER.").Replace("$USER", _CopilotLogin)
			};
			return;
		}
		bool openAI = _Configuration.Provider == ModelProvider.OPENAI_COMPATIBLE && _ModelTest._IsOpenAI(_TextEndpoint.Text.Trim());
		_LabelKey.Text = openAI ? _T("key.required", "API key") : _T("key", "API key (optional)");
		_LabelStatus.Text = _NeedsOpenAIKey() ?
			_T("key.openai.missing", "OpenAI requires an API key. Create one at platform.openai.com/api-keys.") : string.Empty;
	}


	/// <summary>Explains authentication failures without echoing the provider response.</summary>
	/// <returns>Returns a localized message.</returns>
	private string _AuthenticationMessage()
	{
		return string.IsNullOrWhiteSpace(_TextKey.Text) ?
			_T("api.auth.required", "This endpoint requires an API key.") :
			_T("api.auth.rejected", "The endpoint rejected the API key. Check that the key belongs to this provider.");
	}


	/// <summary>Explains the provider limit reported by a catalog or model request.</summary>
	/// <param name="error">Limit error returned by the provider.</param>
	/// <returns>Returns a localized message with the relevant recovery action.</returns>
	private string _LimitMessage(_ModelLimitException error)
	{
		return error._Code switch
		{
			"credit_balance_exhausted" => _T("limit.credits", "No API credits remain. Check Billing for the organization that owns this API key."),
			"organization_spend_limit_exceeded" or "project_spend_limit_exceeded" or "api_key_spend_limit_exceeded" =>
				_T("limit.spend", "An API spending limit was reached. Check the spending limits for this API key, project or organization."),
			"organization_usage_limit_exceeded" or "insufficient_quota" =>
				_T("limit.quota", "API quota is unavailable. Check the credit balance and usage limits for the organization that owns this API key."),
			"rate_limit_exceeded" or "slow_down" =>
				_T("limit.rate", "The API rate limit was reached. Wait briefly before trying again."),
			_ => _T("test.limit", "The provider returned HTTP 429 without specifying the limit. Check your API account or try again later.")
		};
	}


	/// <summary>Describes a rejected chat request using the provider's structured details.</summary>
	/// <param name="error">Provider rejection.</param>
	/// <returns>Returns a localized message with any safe diagnostics.</returns>
	private string _BadRequestMessage(_ModelRequestException error)
	{
		string text = !_Configuration.UseOllama && _ModelTest._IsAzureOpenAI(_Configuration.ApiAddress) ?
			_T("test.azure.badrequest", "Azure rejected the chat request (HTTP 400). Use your resource’s /openai/v1/ base URL and a deployment that supports Chat Completions.") :
			_T("test.badrequest", "The provider rejected the chat request (HTTP 400). Check the base address and model.");
		if(error._Code != null)
		{
			text += "\n\n" + _T("test.error.code", "Provider code: $CODE").Replace("$CODE", error._Code);
		}
		if(error._Parameter != null)
		{
			text += "\n\n" + _T("test.error.parameter", "Parameter: $PARAMETER").Replace("$PARAMETER", error._Parameter);
		}
		return text;
	}


	/// <summary>Runs a cancellable provider operation with input fields held stable.</summary>
	/// <param name="action">Operation to run.</param>
	/// <returns>Returns a task that completes after the UI has been restored.</returns>
	private async Task _RunAsync(Func<CancellationToken, Task> action)
	{
		if(_Operation != null) { return; }
		_ReadFields();
		using CancellationTokenSource operation = new();
		_Operation = operation;
		UseWaitCursor = true;
		_CboProvider.Enabled = _TextEndpoint.Enabled = _TextKey.Enabled = _CboModel.Enabled = _LinkCopilot.Enabled = _CboAccount.Enabled = false;
		_ButtonOK.Enabled = _ButtonTest.Enabled = false;
		_ButtonCancel.Text = _T("stop", "Stop");
		_LabelStatus.Text = _T("working", "Connecting…");
		try { await action(operation.Token); }
		catch(OperationCanceledException) when(operation.IsCancellationRequested) { _LabelStatus.Text = _T("stopped", "Operation cancelled."); }
		catch(Exception ex)
		{
			UseWaitCursor = false;
			_LabelStatus.Text = _T("failed", "The operation failed.");
			ThemedMessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
		finally
		{
			_Operation = null;
			UseWaitCursor = false;
			_CboProvider.Enabled = _TextEndpoint.Enabled = _TextKey.Enabled = _CboModel.Enabled = _LinkCopilot.Enabled = _CboAccount.Enabled = true;
			_ButtonOK.Enabled = _ButtonTest.Enabled = true;
			_ButtonCancel.Enabled = true;
			_ButtonCancel.Text = _T("cancel", "Cancel");
		}
	}


	/// <summary>Prepares the selected Ollama model: starts or installs a local Ollama and downloads the model if it is missing.</summary>
	/// <param name="test">True if the model is tested afterwards, false if the settings are accepted. They can be accepted despite an error.</param>
	/// <returns>Returns true to continue, false if the user cancelled or a model to test could not be prepared.</returns>
	private async Task<bool> _PrepareAsync(bool test)
	{
		bool rval = false;
		string? error = null;

		await _RunAsync(async token =>
		{
			try
			{
				await _Configuration.PrepareAsync(m =>
				{
					// Queued messages can arrive after the operation has ended.
					if(_Operation != null && _Operation.Token == token && !token.IsCancellationRequested) { _LabelStatus.Text = m; }
				}, _LookUp, token);
				token.ThrowIfCancellationRequested();
				rval = true;
			}
			catch(Exception) when(token.IsCancellationRequested) { throw new OperationCanceledException(token); }
			catch(Exception ex)
			{
				_LabelStatus.Text = _T("failed", "The operation failed.");
				error = ex.Message;
			}
		});
		if(error == null || IsDisposed) { return rval; }
		if(test)
		{
			ThemedMessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
			return false;
		}

		return ThemedMessageBox.Show(this, _T("prepare.failed", "The model could not be prepared: $ERROR\n\nUse these settings anyway?").Replace("$ERROR", error), Text,
									 MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
	}


	/// <summary>Sends a test message to the selected model and shows the result.</summary>
	/// <returns>Returns null, or the question whether to prepare the model if a local Ollama or its model is not available.</returns>
	private async Task<string?> _TestAsync()
	{
		string? rval = null;

		await _RunAsync(async token =>
		{
			_LabelStatus.Text = _T("test.running", "Sending a short test message…");
			try
			{
				bool hasText = await _Configuration.TestAsync(token);
				_LabelStatus.Text = hasText ? _T("test.ok", "The model returned a response.") :
											  _T("test.empty", "The model responded but returned no text for the test message.");
			}
			catch(_ModelRequestException ex)
			{
				UseWaitCursor = false;
				_LabelStatus.Text = _T("failed", "The operation failed.");
				ThemedMessageBox.Show(this, _BadRequestMessage(ex), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
			catch(_Copilot._SignInRequiredException)
			{
				_CopilotLogin = null;
				_ResetChoices();
				_UpdateCredentials();
			}
			catch(HttpRequestException ex) when(ex.StatusCode == HttpStatusCode.Unauthorized)
			{
				_LabelStatus.Text = _AuthenticationMessage();
			}
			catch(HttpRequestException ex) when(ex.StatusCode == HttpStatusCode.Forbidden)
			{
				_LabelStatus.Text = _T("test.forbidden", "The provider denied access to chat or to this model.");
			}
			catch(_ModelLimitException ex)
			{
				_LabelStatus.Text = _LimitMessage(ex);
			}
			catch(HttpRequestException ex) when(_Configuration.UseOllama &&
				 ModelConfiguration._IsLocalOllama(_Configuration.OllamaAddress) &&
				 (ex.StatusCode == HttpStatusCode.NotFound ||
				  ex.HttpRequestError == HttpRequestError.ConnectionError))
			{
				rval = ex.StatusCode == HttpStatusCode.NotFound ?
					_T("test.download", "The model “$MODEL” is not installed. Download it now?").Replace("$MODEL", _Configuration.OllamaModel) :
					_T("test.start", "Ollama is not running. Start it now, and download the model if it is missing?");
				_LabelStatus.Text = _T("test.local.unavailable", "Ollama is not running or the model is not installed. OK starts Ollama and downloads the model; you can test it afterwards.");
			}
			catch(HttpRequestException ex) when(ex.StatusCode == HttpStatusCode.NotFound)
			{
				_LabelStatus.Text = _T("test.notfound", "The provider could not find this model or chat endpoint. Check the model ID and base address.");
			}
			catch(OperationCanceledException) when(!token.IsCancellationRequested)
			{
				_LabelStatus.Text = _T("test.timeout", "The model test timed out.");
			}
			catch(TimeoutException) when(_Configuration.Provider == ModelProvider.GITHUB_COPILOT)
			{
				_LabelStatus.Text = _T("test.timeout", "The model test timed out.");
			}
			catch(Exception ex) when(_Configuration.Provider != ModelProvider.GITHUB_COPILOT && ex is (JsonException or InvalidDataException))
			{
				_LabelStatus.Text = _T("test.invalid", "The endpoint did not return an OpenAI-compatible chat response.");
			}
		});
		return rval;
	}


	/// <summary>Replaces the model choices while preserving a manually entered model ID.</summary>
	/// <param name="models">Available model IDs.</param>
	/// <param name="selectFirst">Whether to select the first choice when the field is empty.</param>
	private void _SetModelChoices(IEnumerable<string> models, bool selectFirst = false)
	{
		string model = _CboModel.Text;
		_CboModel.Items.Clear();
		_CboModel.Items.AddRange(models.Select(id => new ListItem(id)
		{
			Detail = _Installed == null ? null :
				_Installed.Contains(_ModelCatalog._ModelKey(id)) ? _T("installed", "Installed") : _T("download", "Download")
		}));
		if(selectFirst && model.Length == 0 && _CboModel.Items.Count > 0) { _CboModel.SelectedIndex = 0; }
		else if(_CboModel.Text != model) { _CboModel.Text = model; }
	}


	/// <summary>Shows the models returned by the provider.</summary>
	/// <param name="models">Available model IDs.</param>
	private void _ShowModels(IReadOnlyList<string> models)
	{
		_SetModelChoices(models, selectFirst: true);
		_LabelStatus.Text = models.Count == 0
			? _T("empty", "Connected. The server returned an empty model list.")
			: _T("count", "Connected. Available models: $COUNT.").Replace("$COUNT", models.Count.ToString(CultureInfo.CurrentCulture));
	}


	/// <summary>Clears the inventory when changing providers or endpoints.</summary>
	private void _ResetChoices()
	{
		_Installed = null;
		_SetModelChoices(_Configuration.UseOllama && ModelConfiguration._IsLocalOllama(_TextEndpoint.Text.Trim())
			? _ModelCatalog._Choices([], []) : []);
	}


	/// <summary>Shows installed and downloadable models while preserving the editable selection.</summary>
	/// <param name="connection">Verified local connection.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a task that completes after the catalog is shown.</returns>
	private async Task _ShowLocalAsync(OllamaConnection connection, CancellationToken token)
	{
		string[] recommendations = await _ModelCatalog._RecommendationsAsync(connection, token);
		token.ThrowIfCancellationRequested();
		_Installed = connection.Models.Select(_ModelCatalog._ModelKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
		_SetModelChoices(_ModelCatalog._Choices(connection.Models, recommendations));
		_LabelStatus.Text = _T("choose", "Choose a model or enter its name. OK downloads a missing model.");
	}


	/// <summary>Probes the local endpoint without starting or installing a service.</summary>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a task that completes when discovery finishes.</returns>
	private async Task _RefreshLocalAsync(CancellationToken token)
	{
		OllamaConnection? connection = await new OllamaSetup(new Uri(_Configuration.OllamaAddress)).TryConnectAsync(token);
		if(connection != null) { await _ShowLocalAsync(connection, token); return; }
		_ResetChoices();
		_LabelStatus.Text = _T("offline", "Ollama is not running. OK starts it, or installs it if necessary, and downloads a missing model.");
	}

	/// <summary>Shows the Copilot accounts that are signed in.</summary>
	/// <param name="accounts">Names of the accounts.</param>
	private void _ShowAccounts(IReadOnlyList<string> accounts)
	{
		bool loading = _Loading;

		_Loading = true;
		_CboAccount.Items.Clear();
		foreach(string i in accounts) { _CboAccount.Items.Add(i); }
		_CboAccount.SelectedIndex = accounts.ToList().FindIndex(m => m.Equals(_CopilotLogin, StringComparison.OrdinalIgnoreCase));
		_Loading = loading;
	}


	/// <summary>Refreshes Copilot account and model information, optionally starting browser authorization.</summary>
	/// <param name="signIn">Whether the user requested sign-in.</param>
	/// <param name="token">Cancellation token.</param>
	/// <returns>Returns a task that completes after discovery.</returns>
	private async Task _RefreshCopilotAsync(bool signIn, CancellationToken token)
	{
		Action<Uri>? openBrowser = signIn ? address => Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true })?.Dispose() : null;
		if(signIn) { _LabelStatus.Text = _T("copilot.browser", "Finish signing in in your browser, then return here."); }
		try
		{
			_Copilot._Connection account = await _Copilot._ConnectAsync(_Configuration.CopilotAccount, openBrowser, token);
			_CopilotLogin = account._Login;
			if(signIn && !string.IsNullOrEmpty(_CopilotLogin)) { _Configuration.CopilotAccount = _CopilotLogin; }
			_ShowAccounts(account._Accounts);
			if(_CopilotLogin != null)
			{
				_ShowModels(account._Models);
			}
			else
			{
				_ResetChoices();
			}
			_UpdateCredentials();
			if((_CopilotLogin != null) && (account._Error != null))
			{
				_LabelStatus.Text += " " + _T("copilot.failed", "The models could not be loaded.");
				ThemedMessageBox.Show(this, account._Error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
			else if(_CopilotLogin != null)
			{
				_LabelStatus.Text += " " + (account._Models.Length == 0 ?
					_T("copilot.empty", "Your account has no available Copilot models. Check your Copilot access and organization settings.") :
					_T("copilot.count", "Available models: $COUNT.").Replace("$COUNT", account._Models.Length.ToString(CultureInfo.CurrentCulture)));
			}
		}
		catch(OperationCanceledException) when(!token.IsCancellationRequested)
		{
			_LabelStatus.Text = _T("copilot.timeout", "The Copilot connection or sign-in timed out.");
		}
	}


	/// <summary>Discovers a local Ollama installation or an existing Copilot account.</summary>
	/// <returns>Returns a task that completes after discovery.</returns>
	private Task _RefreshProfileAsync()
	{
		if(_Configuration.Provider == ModelProvider.GITHUB_COPILOT) { return _RunAsync(token => _RefreshCopilotAsync(false, token)); }
		if(_Configuration.UseOllama && ModelConfiguration._IsLocalOllama(_TextEndpoint.Text.Trim())) { return _RunAsync(_RefreshLocalAsync); }
		return Task.CompletedTask;
	}


	/// <summary>Checks whether an asynchronous catalog result still belongs to the displayed endpoint.</summary>
	/// <param name="profile">Provider settings at the time of the request.</param>
	/// <returns>Returns true if the result may still be applied to the model list.</returns>
	private bool _IsCurrentEndpoint(ModelConfiguration profile)
	{
		return !IsDisposed && _Operation == null && _Configuration.Provider == profile.Provider &&
			(profile.UseOllama ? _TextEndpoint.Text.Trim() == profile.OllamaAddress :
								 _TextEndpoint.Text.Trim() == profile.ApiAddress && _TextKey.Text.Trim() == profile.ApiKey);
	}


	/// <summary>Cancels an active operation or closes the dialog.</summary>
	private void _Cancel()
	{
		if(_Operation is null) { DialogResult = DialogResult.Cancel; return; }
		_Operation.Cancel();
		_ButtonCancel.Enabled = false;
		_LabelStatus.Text = _Configuration.UseOllama ? _T("stopping", "Stopping… An active installer will finish first.") :
													 _T("stopping.connection", "Stopping…");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Displays the supplied configuration and discovers local models.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _Window_Shown(object? sender, EventArgs e)
	{
		_Loading = true;
		_CboProvider.SelectedIndex = (int) _Configuration.Provider;
		_ShowProfile();
		await _RefreshProfileAsync();
	}


	/// <summary>Loads an external model list when the user opens the dropdown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _CboModel_DropDown(object? sender, EventArgs e)
	{
		if(_Operation != null) { return; }
		if(_Configuration.Provider == ModelProvider.GITHUB_COPILOT)
		{
			if(_CboModel.Items.Count == 0 && _CopilotLogin != null) { await _RefreshProfileAsync(); }
			return;
		}
		if(_Configuration.UseOllama && ModelConfiguration._IsLocalOllama(_TextEndpoint.Text.Trim()))
		{
			if(_Installed == null) { await _RunAsync(_RefreshLocalAsync); }
			return;
		}
		if(_CboModel.Items.Count > 0 || _NeedsOpenAIKey()) { return; }
		_ReadFields();
		ModelConfiguration profile = _Configuration._Copy();
		try
		{
			IReadOnlyList<string> models = await _ModelCatalog._ListAsync(profile, CancellationToken.None);
			if(_IsCurrentEndpoint(profile)) { _ShowModels(models); }
		}
		catch(_ModelLimitException ex)
		{
			if(_IsCurrentEndpoint(profile)) { _LabelStatus.Text = _LimitMessage(ex); }
		}
		catch(HttpRequestException ex) when(ex.StatusCode == HttpStatusCode.Unauthorized)
		{
			if(_IsCurrentEndpoint(profile)) { _LabelStatus.Text = _AuthenticationMessage(); }
		}
		catch(Exception ex)
		{
			if(_IsCurrentEndpoint(profile)) { _LabelStatus.Text = ex.Message; }
		}
	}


	/// <summary>Switches the active draft.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _CboProvider_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Loading || _CboProvider.SelectedIndex < 0) { return; }
		_ReadFields();
		_Configuration.Provider = (ModelProvider) _CboProvider.SelectedIndex;
		_ShowProfile();
		await _RefreshProfileAsync();
	}

	/// <summary>Uses another Copilot account and loads its models.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _CboAccount_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Loading || (_CboAccount.SelectedIndex < 0)) { return; }
		_Configuration.CopilotAccount = ((string) _CboAccount.SelectedItem!);
		await _RefreshProfileAsync();
	}


	/// <summary>Signs in to GitHub Copilot without saving the model configuration.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _LinkCopilot_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
	{
		await _RunAsync(token => _RefreshCopilotAsync(true, token));
	}


	/// <summary>Clears endpoint-specific credentials and cached model suggestions.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextEndpoint_TextChanged(object? sender, EventArgs e)
	{
		if(_Loading) { return; }
		_TextKey.Clear();
		_ResetChoices();
		_CboModel.Text = string.Empty;
		_UpdateCredentials();
	}


	/// <summary>Discards external suggestions obtained with different credentials.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextKey_TextChanged(object? sender, EventArgs e)
	{
		if(_Loading || _Configuration.Provider != ModelProvider.OPENAI_COMPATIBLE) { return; }
		_SetModelChoices([]);
		_UpdateCredentials();
	}


	/// <summary>Clears the previous test result after the model changes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _CboModel_TextChanged(object? sender, EventArgs e)
	{
		if(!_Loading && _ShowingTestStatus) { _UpdateCredentials(); }
	}


	/// <summary>Tests the selected model without accepting or saving the draft. Offers to download a missing local model first.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonTest_Click(object? sender, EventArgs e)
	{
		_ShowingTestStatus = true;
		if(_NeedsOpenAIKey())
		{
			_UpdateCredentials();
			_TextKey.Focus();
			return;
		}
		if(string.IsNullOrWhiteSpace(_CboModel.Text))
		{
			_LabelStatus.Text = _T("test.choose", "Select a model or enter its ID first.");
			_CboModel.Focus();
			return;
		}

		string? question = await _TestAsync();
		if(question == null || IsDisposed) { return; }
		if(ThemedMessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { return; }
		if(!await _PrepareAsync(true) || IsDisposed) { return; }

		// The list shows the model as installed.
		await _RunAsync(_RefreshLocalAsync);
		if(IsDisposed) { return; }
		_ShowingTestStatus = true;
		await _TestAsync();
	}


	/// <summary>Prepares an Ollama model and returns the edited values to the owner without persisting them.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonOK_Click(object? sender, EventArgs e)
	{
		if(_Operation != null) { return; }
		_ReadFields();
		try
		{
			_Configuration._Validate();
			if(_Configuration.UseOllama && !await _PrepareAsync(false)) { return; }
			if(IsDisposed) { return; }
			Configuration = _Configuration;
			DialogResult = DialogResult.OK;
		}
		catch(Exception ex) { ThemedMessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
	}


	/// <summary>Closes the dialog or interrupts the current operation.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCancel_Click(object? sender, EventArgs e)
	{
		_Cancel();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if(_Operation != null && e.CloseReason == CloseReason.UserClosing) { _Cancel(); e.Cancel = true; }
		base.OnFormClosing(e);
	}
}
