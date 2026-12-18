namespace Robbiblubber.Util.LanguageModels.Controls;

using System.ComponentModel;
using System.Security.Cryptography;

using Eto.Drawing;
using Eto.Forms;

using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>Sets or verifies a model configuration password using the rqoon dialog pattern.</summary>
internal sealed class _ModelPasswordWindow: Dialog<DialogResult>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves model settings captions.</summary>
	private readonly Func<string, string, string>? _LookUp;


	/// <summary>Verifies the entered password when unlocking.</summary>
	private readonly Func<string, Task<bool>>? _Unlock;


	/// <summary>Password input.</summary>
	private readonly PasswordBox _TextPassword = new();


	/// <summary>Confirmation input.</summary>
	private readonly PasswordBox _TextConfirm = new();


	/// <summary>Validation message.</summary>
	private readonly Label _Error = new() { Wrap = WrapMode.Word, Width = 380 };


	/// <summary>Accept button.</summary>
	private readonly ThemedButton _ButtonOK = new();


	/// <summary>Cancel button.</summary>
	private readonly ThemedButton _ButtonCancel = new();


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
		Title = unlock == null ? _T("password.create", "Set Password") : _T("password.unlock", "Unlock model configuration");
		Resizable = Minimizable = Maximizable = ShowInTaskbar = false;
		Padding = new Padding(12);
		Result = DialogResult.Cancel;

		string prompt = unlock == null ? _T("password.set.prompt", "Set a password for “$FILE”.") :
										 _T("password.unlock.prompt", "Enter the password for “$FILE”.");
		Label instruction = new() { Wrap = WrapMode.Word, Width = 380, Text = prompt.Replace("$FILE", file) };

		TableLayout fields = new() { Spacing = new Size(8, 6) };
		_AddRow(fields, _T("password.label", "Password"), _TextPassword);
		if(unlock == null)
		{
			_AddRow(fields, _T("password.confirm", "Confirm"), _TextConfirm);
			fields.Rows.Add(new TableRow(new Panel(), new TableCell(new PasswordStrengthIndicator { Source = _TextPassword, Height = 14 }, true)));
			_TextConfirm.TextChanged += _Text_TextChanged;
		}

		_ButtonOK.Text = _T("ok", "OK");
		_ButtonCancel.Text = _T("cancel", "Cancel");
		TableLayout buttons = new() { Spacing = new Size(6, 0) };
		buttons.Rows.Add(new TableRow(new TableCell(null, true), _ButtonOK, _ButtonCancel));

		TableLayout layout = new() { Spacing = new Size(0, 8) };
		layout.Rows.Add(new TableRow(instruction));
		layout.Rows.Add(new TableRow(fields));
		layout.Rows.Add(new TableRow(_Error));
		layout.Rows.Add(new TableRow(buttons));
		Content = layout;

		_ButtonOK.IsDefault = true;
		_ButtonCancel.IsCancel = true;
		_ButtonOK.Click += _OK_Click;
		_ButtonCancel.Click += _Cancel_Click;
		_TextPassword.TextChanged += _Text_TextChanged;
		_UpdateState();
		ThemeManager.Apply(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a labelled input to the dialog.</summary>
	/// <param name="layout">Parent layout.</param>
	/// <param name="caption">Localized caption.</param>
	/// <param name="field">Input control.</param>
	private static void _AddRow(TableLayout layout, string caption, Control field)
	{
		Label label = new() { Text = caption, VerticalAlignment = VerticalAlignment.Center };
		Accessibility.SetLabeledBy(field, label);
		layout.Rows.Add(new TableRow(label, new TableCell(field, true)));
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
	internal string _Password => _TextPassword.Text ?? string.Empty;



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
		if(_Busy || (!_ButtonOK.Enabled)) { return; }
		if(_Unlock == null) { Close(DialogResult.Ok); return; }
		_Busy = true;
		_TextPassword.Enabled = _ButtonOK.Enabled = _ButtonCancel.Enabled = false;
		string error;
		try
		{
			if(await _Unlock(_Password)) { _Busy = false; Close(DialogResult.Ok); return; }
			error = _T("password.invalid", "The password is incorrect or the file is damaged.");
		}
		catch(CryptographicException) { error = _T("password.invalid", "The password is incorrect or the file is damaged."); }
		catch(Exception ex) { error = ex.Message; }
		finally
		{
			_Busy = false;
			_TextPassword.Enabled = _ButtonCancel.Enabled = true;
			_UpdateState();
		}
		_Error.Text = error;
		_TextPassword.Focus();
	}


	/// <summary>Closes the dialog unless a password is being verified.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Cancel_Click(object? sender, EventArgs e)
	{
		if(!_Busy) { Close(DialogResult.Cancel); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Window                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnClosing(CancelEventArgs e)
	{
		if(_Busy) { e.Cancel = true; }
		base.OnClosing(e);
	}
}
