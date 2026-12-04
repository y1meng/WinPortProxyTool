using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace WinPortProxyTool;

internal enum PortProxyCommand { Add, SetTarget, Remove }

internal interface IPortProxyClient
{
    Task<IReadOnlyList<PortProxyEntry>> ReadAsync(CancellationToken cancellationToken);
    void EnsureAdministrator();
    Task ApplyAsync(PortProxyCommand command, PortProxyEntry entry, CancellationToken cancellationToken);
}

internal sealed class PortProxyClient : IPortProxyClient
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(10);
    private static readonly Regex IpVersion = new(@"ipv\s*[46]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public async Task<IReadOnlyList<PortProxyEntry>> ReadAsync(CancellationToken cancellationToken) =>
        Parse(await RunAsync(["show", "all"], cancellationToken).ConfigureAwait(false));

    public void EnsureAdministrator()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("PortProxy is only available on Windows.");
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Changing system PortProxy rules requires an elevated process.");
    }

    public async Task ApplyAsync(PortProxyCommand command, PortProxyEntry entry, CancellationToken cancellationToken)
    {
        if (!entry.IsValid())
            throw new InvalidDataException("Invalid PortProxy command parameters.");

        var verb = command switch
        {
            PortProxyCommand.Add => "add",
            PortProxyCommand.SetTarget => "set",
            PortProxyCommand.Remove => "delete",
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        var arguments = new List<string> { verb, entry.Mode, $"listenaddress={entry.ListenAddress}",
            $"listenport={entry.ListenPort}", "protocol=tcp" };
        if (command != PortProxyCommand.Remove)
        {
            arguments.Add($"connectaddress={entry.TargetAddress}");
            arguments.Add($"connectport={entry.TargetPort}");
        }
        await RunAsync(arguments, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<string> RunAsync(IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("PortProxy is only available on Windows.");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(CommandTimeout);
        cancellationToken.ThrowIfCancellationRequested();
        var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("interface");
        startInfo.ArgumentList.Add("portproxy");
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo) ?? throw new IOException("Could not start netsh.exe.");
        using var stdout = process.StandardOutput;
        using var stderr = process.StandardError;
        var output = stdout.ReadToEndAsync(deadline.Token);
        var errors = stderr.ReadToEndAsync(deadline.Token);
        try
        {
            await Task.WhenAll(output, errors, process.WaitForExitAsync(deadline.Token)).WaitAsync(deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(); }
            catch (InvalidOperationException) { /* The command already exited. */ }
            catch (Win32Exception) { /* Termination is best-effort. */ }
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("The netsh portproxy command timed out.");
        }

        if (process.ExitCode != 0)
            throw new IOException($"The netsh portproxy command failed (exit code {process.ExitCode}).");
        if (!string.IsNullOrWhiteSpace(await errors.ConfigureAwait(false)))
            throw new IOException("The netsh portproxy command reported an error.");

        return await output.ConfigureAwait(false);
    }

    internal static IReadOnlyList<PortProxyEntry> Parse(string output)
    {
        var lines = output.Split(['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var rules = new List<PortProxyEntry>();
        for (var index = 0; index < lines.Length;)
        {
            // Headings are localized; use the IP versions and four-column divider instead of translated labels.
            var versions = IpVersion.Matches(lines[index]);
            if (versions.Count != 2 || !StartsTable(lines, index))
                throw new InvalidDataException("Unrecognized netsh portproxy table header.");
            var mode = $"v{versions[0].Value[^1]}tov{versions[1].Value[^1]}";
            index += 3;

            while (index < lines.Length && !StartsTable(lines, index))
            {
                var columns = SplitColumns(lines[index++]);
                if (columns.Length != 4)
                    throw new InvalidDataException("Unrecognized netsh portproxy table row.");
                var entry = new PortProxyEntry(mode, columns[0], columns[1], columns[2], columns[3]);
                if (!entry.IsValid())
                    throw new InvalidDataException("Invalid netsh portproxy table row.");
                rules.Add(entry);
            }
        }
        return rules;
    }

    private static bool StartsTable(string[] lines, int index) => index + 2 < lines.Length &&
        SplitColumns(lines[index + 2]) is { Length: 4 } divider &&
        divider.All(column => column.Length >= 3 && column.All(character => character == '-'));

    private static string[] SplitColumns(string line) => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
