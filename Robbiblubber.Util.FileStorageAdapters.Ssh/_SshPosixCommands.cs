namespace Robbiblubber.Util.FileStorageAdapters.Ssh;



/// <summary>Builds commands for the GNU/Linux SSH file-system backend.</summary>
internal static class _SshPosixCommands
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Quotes a string for use in a shell command.</summary>
    /// <param name="value">The string to quote.</param>
    /// <returns>Returns the quoted string.</returns>
    public static string Quote(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return "'" + value.Replace("'", "'\"'\"'", StringComparison.Ordinal) + "'";
    }


    /// <summary>Gets the command to retrieve the current working directory.</summary>
    /// <returns>Returns the command string.</returns>
    public static string GetWorkingDirectory()
    {
        return "pwd -P";
    }


    /// <summary>Gets the command to retrieve information about a file or directory.</summary>
    /// <param name="path">The path to the file or directory.</param>
    /// <returns>Returns the command string.</returns>
    public static string GetInfo(string path)
    {
        return
            $"p={Quote(path)}; " +
            "if [ ! -e \"$p\" ] && [ ! -L \"$p\" ]; then exit 44; fi; " +
            "if [ -L \"$p\" ]; then printf 'l\\0'; else printf 'n\\0'; fi; " +
            "if [ -d \"$p\" ]; then printf 'd\\0'; elif [ -f \"$p\" ]; then printf 'f\\0'; else printf 'o\\0'; fi; " +
            "if [ -e \"$p\" ]; then stat -L --printf='%s\\0%W\\0%Y\\0' -- \"$p\"; " +
            "else stat --printf='%s\\0%W\\0%Y\\0' -- \"$p\"; fi";
    }


    /// <summary>Gets the command to list the contents of a directory.</summary>
    /// <param name="path">The path to the directory.</param>
    /// <returns>Returns the command string.</returns>
    public static string GetListing(string path)
    {
        return $"find -H {Quote(path)} -mindepth 1 -maxdepth 1 -print0";
    }


    /// <summary>Gets the command to calculate the size of a directory.</summary>
    /// <param name="path">The path to the directory.</param>
    /// <returns>Returns the command string.</returns>
    public static string GetDirectorySize(string path)
    {
        return $"find {Quote(path)} -type f -printf '%s\\0'";
    }


    /// <summary>Gets the command to read the contents of a file.</summary>
    /// <param name="path">The path to the file.</param>
    /// <returns>Returns the command string.</returns>
    public static string ReadFile(string path)
    {
        return $"cat -- {Quote(path)}";
    }


    /// <summary>Gets the command to upload a file completely before publishing its destination name.</summary>
    /// <remarks>Requires GNU mktemp, chmod, wc, ln and mv. Overwriting preserves the existing Unix mode bits; ownership and ACLs are not copied. Create-only publication requires hard-link support in the destination directory.</remarks>
    /// <param name="path">The path to the file.</param>
    /// <param name="overwrite">Whether to overwrite the file if it exists.</param>
    /// <param name="length">The expected number of source bytes.</param>
    /// <returns>Returns the command string.</returns>
    public static string WriteFile(string path, bool overwrite, long length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return
            $"p={Quote(path)}; " +
            "d=${p%/*}; [ \"$d\" != \"$p\" ] || d=.; t=$(mktemp -- \"$d/.rush.XXXXXXXXXX\") || exit $?; " +
            "trap 'rm -f -- \"$t\"' 0; trap 'exit 130' INT; trap 'exit 143' TERM; " +
            "cat > \"$t\" || exit $?; " +
            $"[ \"$(wc -c < \"$t\")\" -eq {length.ToString(System.Globalization.CultureInfo.InvariantCulture)} ] || {{ printf 'incomplete upload\\n' >&2; exit 24; }}; " +
            (overwrite ? "if [ -e \"$p\" ] || [ -L \"$p\" ]; then chmod --reference=\"$p\" -- \"$t\" || exit $?; else chmod =rw -- \"$t\" || exit $?; fi; " : "chmod =rw -- \"$t\" || exit $?; ") +
            (overwrite ? "mv -fT -- \"$t\" \"$p\"" : "ln -T -- \"$t\" \"$p\"");
    }


    /// <summary>Gets the command to create a directory.</summary>
    /// <param name="path">The path to the directory.</param>
    /// <returns>Returns the command string.</returns>
    public static string CreateDirectory(string path)
    {
        return
            $"p={Quote(path)}; " +
            "if [ -e \"$p\" ] || [ -L \"$p\" ]; then " +
            "if [ -d \"$p\" ]; then exit 0; else printf 'destination exists and is not a directory\\n' >&2; exit 23; fi; fi; " +
            "mkdir -p -- \"$p\"";
    }


    /// <summary>Gets the command to delete a file.</summary>
    /// <param name="path">The path to the file.</param>
    /// <returns>Returns the command string.</returns>
    public static string DeleteFile(string path)
    {
        return $"rm -- {Quote(path)}";
    }


    /// <summary>Gets the command to delete a directory.</summary>
    /// <param name="path">The path to the directory.</param>
    /// <param name="isLink">Whether the directory is a symbolic link.</param>
    /// <returns>Returns the command string.</returns>
    public static string DeleteDirectory(string path, bool isLink)
    {
        return isLink ? DeleteFile(path) : $"rm -rf -- {Quote(path)}";
    }
}
