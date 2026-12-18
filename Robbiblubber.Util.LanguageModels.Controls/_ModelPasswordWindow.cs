namespace Robbiblubber.Util.LanguageModels.Controls;

using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;

using System.Runtime.Versioning;
using System.Security.Cryptography;



/// <summary>Sets or verifies a model configuration password using the rqoon dialog pattern.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _ModelPasswordWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves model settings captions.</summary>
	private readonly Func<string, string, string>? _LookUp;


	/// <summary>Verifies the entered password when unlocking.</summary>
	private readonly Func<string, Task<bool>>? _Unlock;


	/// <summary>Password input.</summary>
	private readonly ThemedTextBox _TextPassword = new() { UseSystemPasswordChar = true, Dock = DockStyle.Fill };


	/// <summary>Confirmation input.</summary>
	private readonly ThemedTextBox _TextConfirm = new() { UseSystemPasswordChar = true, Dock = DockStyle.Fill };


	/// <summary>Validation message.</summary>
	private readonly Label _Error = new() { AutoSize = true, MaximumSize = new Size(380, 0) };


	/// <summary>Accept button.</summary>
	private readonly ThemedButton _ButtonOK = new() { AutoSize = true };


	/// <summary>Cancel button.</summary>
	private readonly ThemedButton _ButtonCancel = new() { AutoSize = true, DialogResult = DialogResult.Cancel };


	/// <summary>Indicates that password verification is running.</summary>
	private bool _Busy;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a password dialog.</summary>
	/// <param name="file">File name to display.</param>
	/// <param name="lookUp">Optional localization callback.</param>
	/// <param name="unlock">Verifier for an existing password, or null to choose a new password.</param>
	internal _ModelPasswordWindow(string file, Func<string, string, string>? lookUp, Func<string, Task<bool>>? unlock)
	{
		_LookUp = lookUp;
		_Unlock = unlock;
		Text = unlock == null ? _T("password.create", "Set Password") : _T("password.unlock", "Unlock model configuration");
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		StartPosition = FormStartPosition.CenterParent;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MinimizeBox = MaximizeBox = ShowInTaskbar = false;
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;

		TableLayoutPanel layout = new()
		{
			AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top,
			ColumnCount = 2, MinimumSize = new Size(404, 0), Padding = new Padding(12)
		};
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		Controls.Add(layout);

		string prompt = unlock == null ? _T("password.set.prompt", "Set a password for “$FILE”.") :
										 _T("password.unlock.prompt", "Enter the password for “$FILE”.");
		Label instruction = new() { AutoSize = true, MaximumSize = new Size(380, 0), Text = prompt.Replace("$FILE", file) };
		layout.Controls.Add(instruction, 0, 0);
		layout.SetColumnSpan(instruction, 2);
		layout.Controls.Add(new Label { Text = _T("password.label", "Password"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
		layout.Controls.Add(_TextPassword, 1, 1);

		int row = 2;
		if(unlock == null)
		{
			layout.Controls.Add(new Label { Text = _T("password.confirm", "Confirm"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
			layout.Controls.Add(_TextConfirm, 1, row++);
			layout.Controls.Add(new PasswordStrengthIndicator { Source = _TextPassword, Dock = DockStyle.Fill, Height = 14 }, 1, row++);
			_TextConfirm.TextChanged += _Text_TextChanged;
		}
		layout.Controls.Add(_Error, 0, row++);
		layout.SetColumnSpan(_Error, 2);
		_ButtonOK.Text = _T("ok", "OK");
		_ButtonCancel.Text = _T("cancel", "Cancel");
		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
		buttons.Controls.AddRange([_ButtonCancel, _ButtonOK]);
		layout.Controls.Add(buttons, 0, row);
		layout.SetColumnSpan(buttons, 2);
		AcceptButton = _ButtonOK;
		CancelButton = _ButtonCancel;
		_ButtonOK.Click += _OK_Click;
		_TextPassword.TextChanged += _Text_TextChanged;
		_UpdateState();
		ThemeManager.Apply(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves a localized caption.</summary>
	/// <param name="key">Resource key.</param>
	/// <param name="fallback">English caption.</param>
	/// <returns>Returns the resolved caption.</returns>
	private string _T(string key, string fallback)
	{
		return _LookUp?.Invoke("llm:" + key, fallback) ?? fallback;
	}


	/// <summary>Enables OK when the required fields match and reports a mismatch while typing.</summary>
	private void _UpdateState()
	{
		bool match = _Unlock != null || _Password == _TextConfirm.Text;
		_ButtonOK.Enabled = !_Busy && _Password.Length > 0 && match;
		_Error.Text = match || _Password.StartsWith(_TextConfirm.Text, StringComparison.Ordinal) ? string.Empty :
					  _T("password.mismatch", "The passwords do not match.");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the entered password.</summary>
	internal string _Password => _TextPassword.Text;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Updates the live validation state.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Text_TextChanged(object? sender, EventArgs e)
	{
		_UpdateState();
	}


	/// <summary>Accepts a confirmed password or verifies an existing one without blocking the dialog.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _OK_Click(object? sender, EventArgs e)
	{
		if(_Unlock == null) { DialogResult = DialogResult.OK; return; }
		_Busy = UseWaitCursor = true;
		_TextPassword.Enabled = _ButtonOK.Enabled = _ButtonCancel.Enabled = false;
		string error;
		try
		{
			if(await _Unlock(_Password)) { _Busy = false; DialogResult = DialogResult.OK; return; }
			error = _T("password.invalid", "The password is incorrect or the file is damaged.");
		}
		catch(CryptographicException) { error = _T("password.invalid", "The password is incorrect or the file is damaged."); }
		catch(Exception ex) { error = ex.Message; }
		finally
		{
			_Busy = UseWaitCursor = false;
			_TextPassword.Enabled = _ButtonCancel.Enabled = true;
			_UpdateState();
		}
		_Error.Text = error;
		_TextPassword.Focus();
		_TextPassword.SelectAll();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if(_Busy && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; }
		base.OnFormClosing(e);
	}
}
