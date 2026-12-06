using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SplureOSForge.Core;

public readonly record struct RunResult(int ExitCode, string Output);

public static class ProcessRunner
{
    public static async Task<RunResult> RunAsync(string file, string args, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(file, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        using var p = new Process { StartInfo = psi };
        p.Start();
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);

        var output = (await stdout) + (await stderr);
        return new RunResult(p.ExitCode, output.Trim());
    }

    public static Task<RunResult> CmdAsync(string command, CancellationToken ct = default) =>
        RunAsync("cmd.exe", "/d /c " + command, ct);

    public static Task<RunResult> PowerShellAsync(string script, CancellationToken ct = default)
    {

        var wrapped = "$ProgressPreference='SilentlyContinue'; $ErrorActionPreference='Stop'; " + script;
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapped));
        return RunAsync("powershell.exe",
            "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded, ct);
    }
}
