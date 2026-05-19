using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace RevAccountingLauncher.Services;

/// <summary>
/// Starts revAccounting, optionally elevated (verb runas).
/// </summary>
public sealed class RevAccountingProcessLauncher
{
    /// <summary>
    /// Starts the executable. When <paramref name="launchElevated"/> is true, uses UAC (runas).
    /// </summary>
    /// <remarks>
    /// A non-elevated launcher cannot read <see cref="Process.MainModule"/> for an elevated child process.
    /// Detection therefore snapshots processes by <strong>executable base name</strong> before launch and picks
    /// new PIDs afterward (path match when accessible; otherwise single candidate or newest <see cref="Process.StartTime"/>).
    /// </remarks>
    public Process Launch(string exePath, TimeSpan startupTimeout, bool launchElevated)
    {
        exePath = Path.GetFullPath(exePath);
        if (!File.Exists(exePath))
            throw new FileNotFoundException($"Executable not found: {exePath}", exePath);

        var processName = Path.GetFileNameWithoutExtension(exePath);
        var beforeIds = CollectProcessIdsSnapshotByName(processName);

        var workingDirectory = Path.GetDirectoryName(exePath);
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = string.IsNullOrEmpty(workingDirectory) ? Environment.CurrentDirectory : workingDirectory,
            UseShellExecute = true,
        };

        var useRunAs = launchElevated && IsCurrentProcessElevated();
        if (useRunAs)
            psi.Verb = "runas";

        Process? directHandle = null;
        try
        {
            directHandle = Process.Start(psi);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new InvalidOperationException("UAC elevation was cancelled.", ex);
        }

        // Non-elevated start often returns a usable Process immediately.
        if (directHandle != null && !launchElevated)
        {
            Thread.Sleep(400);
            try
            {
                if (!directHandle.HasExited)
                    return directHandle;
            }
            catch
            {
                // Fall through to polling.
            }
        }

        var deadline = DateTime.UtcNow + startupTimeout;
        while (DateTime.UtcNow < deadline)
        {
            var match = FindNewMatchingProcess(exePath, beforeIds);
            if (match != null)
                return match;

            Thread.Sleep(300);
        }

        throw new TimeoutException(
            $"Timed out after {(int)startupTimeout.TotalSeconds}s waiting for process '{processName}' to start.\n" +
            "- Approve the UAC prompt if one appeared.\n" +
            "- Confirm ExecutablePath in appsettings points to the real .exe.\n" +
            "- If the app does not need Administrator, set \"LaunchElevated\": false in appsettings.\n" +
            "- Close other instances of the same program and try again.");
    }

    /// <inheritdoc cref="Launch(string, TimeSpan, bool)" />
    public Process LaunchElevated(string exePath, TimeSpan startupTimeout) =>
        Launch(exePath, startupTimeout, launchElevated: true);

    private static HashSet<int> CollectProcessIdsSnapshotByName(string processNameWithoutExtension)
    {
        var ids = new HashSet<int>();
        foreach (var p in Process.GetProcessesByName(processNameWithoutExtension))
        {
            try
            {
                ids.Add(p.Id);
            }
            catch
            {
                // ignored
            }
        }

        return ids;
    }

    private static Process? FindNewMatchingProcess(string exePath, HashSet<int> beforeIds)
    {
        var name = Path.GetFileNameWithoutExtension(exePath);
        var candidates = new List<Process>();

        foreach (var p in Process.GetProcessesByName(name))
        {
            if (beforeIds.Contains(p.Id))
                continue;

            try
            {
                if (p.HasExited)
                    continue;
            }
            catch
            {
                continue;
            }

            if (PathsEqualSafe(GetMainModulePath(p), exePath))
                return p;

            candidates.Add(p);
        }

        if (candidates.Count == 0)
            return null;

        // Elevated child: MainModule is often inaccessible → trust name + new PID.
        if (candidates.Count == 1)
            return candidates[0];

        return candidates.OrderByDescending(GetProcessStartTimeUtcSafe).FirstOrDefault();
    }

    private static DateTime GetProcessStartTimeUtcSafe(Process process)
    {
        try
        {
            return process.StartTime.ToUniversalTime();
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    private static string? GetMainModulePath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }

    private static bool PathsEqualSafe(string? a, string b)
    {
        if (string.IsNullOrEmpty(a))
            return false;

        return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCurrentProcessElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
