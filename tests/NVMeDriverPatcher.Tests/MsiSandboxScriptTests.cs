using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NVMeDriverPatcher.Tests;

// Pins the lifecycle Test-MsiSandbox.ps1 walks in the guest. Running it needs Windows Sandbox on
// an x64 Windows 11 host, so the suite checks the script's contract rather than the run.
public sealed class MsiSandboxScriptTests
{
    private static string RepoRoot([CallerFilePath] string sourceFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", ".."));

    private static string Script() =>
        File.ReadAllText(Path.Combine(RepoRoot(), "scripts", "Test-MsiSandbox.ps1"));

    [Fact]
    public void Script_FailsFastWithoutWindowsSandbox_AndUsesTheSystem32Copy()
    {
        var script = Script();
        Assert.Contains("[Environment+SpecialFolder]::System", script, StringComparison.Ordinal);
        Assert.Contains("'WindowsSandbox.exe'", script, StringComparison.Ordinal);
        Assert.Contains("Windows Sandbox is unavailable", script, StringComparison.Ordinal);
        Assert.Contains("Is64BitOperatingSystem", script, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"Get-Command", script);
    }

    [Fact]
    public void Wsb_MapsTheMsiReadOnly_AndRunsTheBootstrapByAbsolutePath()
    {
        var script = Script();
        var input = Regex.Match(script,
            @"<HostFolder>\$escapedInput</HostFolder>\s*<SandboxFolder>C:\\NVMeMsiInput</SandboxFolder>\s*<ReadOnly>true</ReadOnly>");
        Assert.True(input.Success, "the MSI folder must be mapped read-only");
        Assert.Contains(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\NVMeMsiSmoke\bootstrap.ps1", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Guest_WalksInstallCheckRepairUninstallAndResidueInOrder()
    {
        var script = Script();
        var steps = new[]
        {
            "$installArgs = @('/i', $msiPath, '/qn', '/norestart'",
            "$installArgs += 'ADDLOCAL=ALL'",           // a first install turns the watchdog feature on
            "Invoke-Step 'install' $msiexec $installArgs",
            "Test-InstalledLayout 'install'",           // Program Files content, service running
            "Invoke-Step 'cli-version' $cliExe @('version')",
            "Invoke-Step 'register-tasks'",
            "task-present",                             // scheduled tasks exist
            "Invoke-Step 'unregister-tasks'",
            "Invoke-Step 'repair' $msiexec @('/fomus'",
            "repair-restored",                          // the files taken away are back
            "Test-InstalledLayout 'repair'",
            "Invoke-Step 'uninstall' $msiexec @('/x'",
            "residue-check",                            // nothing left
        };
        var cursor = 0;
        foreach (var step in steps)
        {
            var at = script.IndexOf(step, cursor, StringComparison.Ordinal);
            Assert.True(at >= 0, $"missing or out of order: {step}");
            cursor = at;
        }

        Assert.Contains(@"SysAdminDoc\NVMePatcher\BootVerify", script, StringComparison.Ordinal);
        Assert.Contains(@"SysAdminDoc\NVMePatcher\WatchdogSweep", script, StringComparison.Ordinal);
        Assert.Contains("NVMeDriverPatcherWatchdog", script, StringComparison.Ordinal);
        Assert.Contains("& $shutdownExe /s /t 0 /f", script, StringComparison.Ordinal); // guest always powers off
    }

    [Fact]
    public void Upgrade_FindsAnX86PreviousRelease_AndNeedsItsFolderGoneAfterwards()
    {
        // Releases through 5.6.0 were x86 packages, so they installed to Program Files (x86) and the
        // upgrade route failed "no exe" looking only in Program Files (24H2 rig, 2026-12-07).
        var script = Script();
        Assert.Contains(@"@($installDir, (Join-Path ${env:ProgramFiles(x86)} 'NVMe Driver Patcher'))", script, StringComparison.Ordinal);
        Assert.Contains("Test-InstalledLayout 'install-previous' -NoService -Folder $previousDir", script, StringComparison.Ordinal);
        Assert.Contains("(Join-Path $previousDir 'NVMeDriverPatcher.Cli.exe') @('version')", script, StringComparison.Ordinal);

        // After the upgrade the old folder has to be gone, not just its files.
        var check = Regex.Match(script,
            @"if \(\$previousDir -ne \$installDir\) \{\s*if \(Test-Path -LiteralPath \$previousDir\) \{.*?throw .*?\}\s*Write-Step 'previous-folder-removed'",
            RegexOptions.Singleline);
        Assert.True(check.Success, "the upgrade route must fail when the older release's folder is still there");
        Assert.True(
            script.IndexOf("upgrade-single-product", StringComparison.Ordinal) < script.IndexOf("previous-folder-removed", StringComparison.Ordinal),
            "the folder check belongs after the upgrade");
    }

    [Fact]
    public void Guest_ResolvesEveryToolByAbsolutePath()
    {
        var script = Script();
        foreach (var tool in new[] { "msiexec.exe", "schtasks.exe", "shutdown.exe" })
            Assert.Contains($"Join-Path $sys32 '{tool}'", script, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"&\s*(msiexec|schtasks|shutdown|sc)(\.exe)?\b", script);
    }
}
