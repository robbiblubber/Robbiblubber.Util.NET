namespace Robbiblubber.Util.LanguageModels;

using System.Security.Cryptography;



/// <summary>Reads password-protected files from the previous configuration format.</summary>
internal static class _ModelPassword
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>PBKDF2 work factor for the version-one file format.</summary>
	private const int _ITERATIONS = 600000;


	/// <summary>Salt size in bytes.</summary>
	private const int _SALT_SIZE = 16;


	/// <summary>AES-GCM nonce size in bytes.</summary>
	private const int _NONCE_SIZE = 12;


	/// <summary>AES-GCM authentication tag size in bytes.</summary>
	private const int _TAG_SIZE = 16;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static properties                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Identifies the password-protected file format and its version.</summary>
	private static ReadOnlySpan<byte> _Header
	{
		get { return "RBLM-PASSWORD-1\0"u8; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Derives an AES-256 key from a password and a file-specific salt.</summary>
	/// <param name="password">User password.</param>
	/// <param name="salt">File-specific salt.</param>
	/// <returns>Returns a key that the caller must clear after use.</returns>
	private static byte[] _Derive(string password, ReadOnlySpan<byte> salt)
	{
		return Rfc2898DeriveBytes.Pbkdf2(password, salt, _ITERATIONS, HashAlgorithmName.SHA256, 32);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks whether a file uses the password format.</summary>
	/// <param name="file">File contents.</param>
	/// <returns>Returns true for a password-protected file.</returns>
	internal static bool _IsProtected(ReadOnlySpan<byte> file)
	{
		return file.StartsWith(_Header);
	}


	/// <summary>Decrypts and authenticates a saved password-protected configuration.</summary>
	/// <param name="file">File contents.</param>
	/// <param name="password">User password.</param>
	/// <returns>Returns the configuration payload.</returns>
	/// <exception cref="CryptographicException">The password was incorrect or the file was damaged.</exception>
	internal static byte[] _Decrypt(ReadOnlySpan<byte> file, string password)
	{
		int offset = _Header.Length + _SALT_SIZE + _NONCE_SIZE + _TAG_SIZE;
		if(!_IsProtected(file) || file.Length <= offset) { throw new CryptographicException("The password-protected configuration is damaged."); }
		byte[] data = new byte[file.Length - offset];
		byte[] key = _Derive(password, file.Slice(_Header.Length, _SALT_SIZE));
		try
		{
			using AesGcm cipher = new(key, _TAG_SIZE);
			cipher.Decrypt(file.Slice(_Header.Length + _SALT_SIZE, _NONCE_SIZE), file[offset..],
						   file.Slice(offset - _TAG_SIZE, _TAG_SIZE), data, _Header);
			return data;
		}
		catch(AuthenticationTagMismatchException)
		{
			CryptographicOperations.ZeroMemory(data);
			throw new CryptographicException("The password is incorrect or the configuration is damaged.");
		}
		finally { CryptographicOperations.ZeroMemory(key); }
	}
}
