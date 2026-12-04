using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

namespace WinPortProxyTool;

internal static class ElevationLauncher
{
    internal static bool IsAdministrator()
    {
        if (!OperatingSystem.IsWindows())
            return false;
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    internal static bool RelaunchForMaintenance(string action)
    {
        var info = CreateElevatedStartInfo();
        if (info is null) return false;
        info.ArgumentList.Add("--maintenance-action");
        info.ArgumentList.Add(action);
        try { using var process = Process.Start(info); return process is not null; }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223) { return false; }
    }

    internal static bool RelaunchForRule(string action, PortProxyEntry? entry)
    {
        var info = CreateElevatedStartInfo();
        if (info is null)
            return false;

        info.ArgumentList.Add("--elevated-rule-action");
        info.ArgumentList.Add(action);
        if (entry is not null)
        {
            info.ArgumentList.Add(entry.ListenAddress);
            info.ArgumentList.Add(entry.ListenPort);
            if (action is "enable" or "disable")
            {
                // Carry the full rule identity so the elevated process cannot toggle a replacement rule.
                info.ArgumentList.Add(entry.Mode);
                info.ArgumentList.Add(entry.TargetAddress);
                info.ArgumentList.Add(entry.TargetPort);
            }
        }

        try
        {
            using var process = Process.Start(info);
            return process is not null;
        }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223)
        {
            return false; // The user canceled the UAC prompt.
        }
    }

    private static ProcessStartInfo? CreateElevatedStartInfo()
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not { Length: > 0 } processPath)
            return null;

        var info = new ProcessStartInfo(processPath) { UseShellExecute = true, Verb = "runas" };
        if (Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            // Under `dotnet app.dll`, argv[0] is the managed DLL; a standalone EXE needs no DLL argument.
            info.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        }
        return info;
    }
}
