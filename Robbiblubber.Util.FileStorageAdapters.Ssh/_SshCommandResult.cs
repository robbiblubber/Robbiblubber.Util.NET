namespace Robbiblubber.Util.FileStorageAdapters.Ssh;



/// <summary>Contains the completed result of an SSH command.</summary>
/// <param name="Output">The standard output of the command.</param>
/// <param name="Error">The standard error of the command.</param>
/// <param name="ExitStatus">The exit status of the command.</param>
internal readonly record struct _SshCommandResult(string Output, string Error, int? ExitStatus);
