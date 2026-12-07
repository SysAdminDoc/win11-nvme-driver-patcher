# Build-CiRelease.ps1
# Runner half of a signed release, called by .github/workflows/release-signed.yml.
# SignPath Foundation signs only files built on GitHub-hosted runners, so the runner publishes the
# eight executables and the MSI here and SignPath signs all nine in one request. The release is then
# finished locally (checksums, Intune/PowerShell/Chocolatey packages, the signed update manifest),
# because the update-manifest key never leaves the maintainer's PC.
# The release checks, publish matrix and MSI steps come from ReleaseBuild.Common.ps1, the same code
# the local builder (Build-ReleaseArtifacts.ps1) runs.
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$OutputDir,
    # Unsigned and test-signed runs only: report stale build rules as a warning. Release-signed runs
    # never pass this, so a release can't ship rules that have gone stale.
    [switch]$AllowStaleRules
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$publishRoot = Join-Path $repoRoot 'publish'
if (-not $OutputDir) { $OutputDir = Join-Path $publishRoot 'ci' }
. (Join-Path $PSScriptRoot 'ReleaseBuild.Common.ps1')

$dotnetPath = (Get-Command dotnet -ErrorAction Stop).Source
Invoke-Checked $dotnetPath @('--version')
$powerShellPath = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'

$releaseVersion = Get-ReleaseVersion $repoRoot
Write-Host "Building NVMe Driver Patcher $releaseVersion"

Invoke-ReleaseChecks -RepoRoot $repoRoot -DotnetPath $dotnetPath -PowerShellPath $powerShellPath -AllowStaleRules:$AllowStaleRules

if (Test-Path -LiteralPath $OutputDir) { Remove-Item -LiteralPath $OutputDir -Recurse -Force }
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

Publish-ReleaseExecutables -RepoRoot $repoRoot -DotnetPath $dotnetPath -Configuration $Configuration
foreach ($entry in Get-ReleaseMatrix) {
    Copy-Item -LiteralPath (Join-Path (Join-Path $repoRoot $entry.Output) $entry.Exe) `
        -Destination (Join-Path $OutputDir $entry.Asset) -Force
}

$msiInput = Join-Path $publishRoot 'msi-input'
New-MsiInput -RepoRoot $repoRoot -DotnetPath $dotnetPath -Configuration $Configuration -MsiInput $msiInput
Invoke-MsiBuild -RepoRoot $repoRoot -MsiInput $msiInput -OutFile (Join-Path $OutputDir "NVMeDriverPatcher-$releaseVersion.msi")
Get-ChildItem -LiteralPath $OutputDir -Filter *.wixpdb | Remove-Item -Force

# SignPath refuses files whose product name or version differ, so catch that here, before the request.
$bad = @()
foreach ($exe in Get-ChildItem -LiteralPath $OutputDir -Filter *.exe) {
    $info = $exe.VersionInfo
    if ($info.ProductName -ne 'NVMe Driver Patcher' -or $info.ProductVersion -ne $releaseVersion) {
        $bad += "$($exe.Name): '$($info.ProductName)' '$($info.ProductVersion)'"
    }
}
if ($bad) { throw "Product metadata SignPath would reject:`n$($bad -join "`n")" }
$files = @(Get-ChildItem -LiteralPath $OutputDir -File)
if ($files.Count -ne 9) { throw "Expected 8 executables and 1 MSI in $OutputDir, found $($files.Count): $($files.Name -join ', ')" }
$files | ForEach-Object { Write-Host ("{0,-45} {1,12:N0} bytes" -f $_.Name, $_.Length) }

if ($env:GITHUB_OUTPUT) {
    "version=$releaseVersion" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
    "dir=$OutputDir" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
}
