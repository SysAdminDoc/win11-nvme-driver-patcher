# Build-CiRelease.ps1
# Runner half of a signed release, called by .github/workflows/release-signed.yml.
# SignPath Foundation signs only files built on GitHub-hosted runners, so the runner publishes the
# eight executables and the MSI here and SignPath signs all nine in one request. The release is then
# finished locally (checksums, Intune/PowerShell/Chocolatey packages, the signed update manifest),
# because the update-manifest key never leaves the maintainer's PC.
# The release checks, publish matrix and WiX arguments mirror Build-ReleaseArtifacts.ps1. Change both together.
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

function Invoke-Checked {
    param([Parameter(Mandatory)] [string]$FilePath, [string[]]$Arguments = @())
    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$FilePath $($Arguments -join ' ') failed with exit code $LASTEXITCODE" }
}

$dotnetPath = (Get-Command dotnet -ErrorAction Stop).Source
Invoke-Checked $dotnetPath @('--version')
$powerShellPath = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'

[xml]$props = Get-Content -Raw (Join-Path $repoRoot 'Directory.Build.props')
$version = ([string]$props.Project.PropertyGroup.VersionPrefix).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Unexpected VersionPrefix '$version' in Directory.Build.props." }
Write-Host "Building NVMe Driver Patcher $version"

& (Join-Path $PSScriptRoot 'Validate-LegacyPowerShellBoundary.ps1') `
    -ScriptPath (Join-Path $repoRoot 'NVMe_Driver_Patcher.ps1')
$global:LASTEXITCODE = 0
& (Join-Path $PSScriptRoot 'Validate-BuildRulesFreshness.ps1') -RepoRoot $repoRoot `
    -FeatureIdsPath (Join-Path $repoRoot 'src\NVMeDriverPatcher.Core\feature_ids.json')
if ($LASTEXITCODE -ne 0) {
    if (-not $AllowStaleRules) { throw 'Bundled windows_build_rules.json is stale or about to go stale; refusing to build a release.' }
    Write-Warning 'Bundled windows_build_rules.json is stale. Continuing only because this is not a release-signed build.'
    $global:LASTEXITCODE = 0
}

Invoke-Checked $dotnetPath @(
    'restore', (Join-Path $repoRoot 'NVMeDriverPatcher.sln'),
    '--force-evaluate', '-p:NuGetAuditMode=all', '-p:NuGetAuditLevel=low'
)
Invoke-Checked $powerShellPath @(
    '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File',
    (Join-Path $PSScriptRoot 'Test-NuGetAuditGate.ps1'), '-DotnetPath', $dotnetPath
)

$matrix = @(
    @{ Project = 'src/NVMeDriverPatcher/NVMeDriverPatcher.csproj'; Runtime = 'win-x64'; Output = 'publish/gui'; Exe = 'NVMeDriverPatcher.exe'; Asset = 'NVMeDriverPatcher.exe' },
    @{ Project = 'src/NVMeDriverPatcher.Cli/NVMeDriverPatcher.Cli.csproj'; Runtime = 'win-x64'; Output = 'publish/cli'; Exe = 'NVMeDriverPatcher.Cli.exe'; Asset = 'NVMeDriverPatcher.Cli.exe' },
    @{ Project = 'src/NVMeDriverPatcher.Tray/NVMeDriverPatcher.Tray.csproj'; Runtime = 'win-x64'; Output = 'publish/tray'; Exe = 'NVMeDriverPatcher.Tray.exe'; Asset = 'NVMeDriverPatcher.Tray.exe' },
    @{ Project = 'src/NVMeDriverPatcher.Watchdog/NVMeDriverPatcher.Watchdog.csproj'; Runtime = 'win-x64'; Output = 'publish/watchdog'; Exe = 'NVMeDriverPatcher.Watchdog.exe'; Asset = 'NVMeDriverPatcher.Watchdog.exe' },
    @{ Project = 'src/NVMeDriverPatcher/NVMeDriverPatcher.csproj'; Runtime = 'win-arm64'; Output = 'publish/arm64/gui'; Exe = 'NVMeDriverPatcher.exe'; Asset = 'NVMeDriverPatcher-win-arm64.exe' },
    @{ Project = 'src/NVMeDriverPatcher.Cli/NVMeDriverPatcher.Cli.csproj'; Runtime = 'win-arm64'; Output = 'publish/arm64/cli'; Exe = 'NVMeDriverPatcher.Cli.exe'; Asset = 'NVMeDriverPatcher.Cli-win-arm64.exe' },
    @{ Project = 'src/NVMeDriverPatcher.Tray/NVMeDriverPatcher.Tray.csproj'; Runtime = 'win-arm64'; Output = 'publish/arm64/tray'; Exe = 'NVMeDriverPatcher.Tray.exe'; Asset = 'NVMeDriverPatcher.Tray-win-arm64.exe' },
    @{ Project = 'src/NVMeDriverPatcher.Watchdog/NVMeDriverPatcher.Watchdog.csproj'; Runtime = 'win-arm64'; Output = 'publish/arm64/watchdog'; Exe = 'NVMeDriverPatcher.Watchdog.exe'; Asset = 'NVMeDriverPatcher.Watchdog-win-arm64.exe' }
)

if (Test-Path -LiteralPath $OutputDir) { Remove-Item -LiteralPath $OutputDir -Recurse -Force }
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

foreach ($entry in $matrix) {
    $project = Join-Path $repoRoot $entry.Project
    $output = Join-Path $repoRoot $entry.Output
    Invoke-Checked $dotnetPath @('restore', $project, '-r', $entry.Runtime)
    Invoke-Checked $dotnetPath @(
        'publish', $project, '-c', $Configuration, '-r', $entry.Runtime,
        '--self-contained', 'true', '-p:PublishSingleFile=true', '--no-restore', '-o', $output
    )
    Copy-Item -LiteralPath (Join-Path $output $entry.Exe) -Destination (Join-Path $OutputDir $entry.Asset) -Force
}

$msiInput = Join-Path $publishRoot 'msi-input'
if (Test-Path -LiteralPath $msiInput) { Remove-Item -LiteralPath $msiInput -Recurse -Force }
New-Item -ItemType Directory -Path $msiInput | Out-Null
foreach ($folder in @('gui', 'cli', 'tray', 'watchdog')) {
    Copy-Item -Path (Join-Path $publishRoot "$folder/*") -Destination $msiInput -Recurse -Force
}
Copy-Item -LiteralPath (Join-Path $repoRoot 'src/NVMeDriverPatcher/nvme.ico') -Destination (Join-Path $msiInput 'icon.ico') -Force

$wix = Join-Path $env:USERPROFILE '.dotnet/tools/wix.exe'
if (-not (Test-Path -LiteralPath $wix -PathType Leaf)) { throw "WiX was not found at '$wix'." }
# -arch x64 keeps the HKLM components out of WOW6432Node (see Build-ReleaseArtifacts.ps1).
Invoke-Checked $wix @(
    'build', '-arch', 'x64',
    (Join-Path $repoRoot 'packaging/wix/NVMeDriverPatcher.wxs'),
    '-d', "PublishDir=$msiInput",
    '-d', "ProjectRoot=$repoRoot",
    '-loc', (Join-Path $repoRoot 'packaging/wix/en-US.wxl'),
    '-bindpath', (Join-Path $repoRoot 'packaging/wix'),
    '-ext', 'WixToolset.UI.wixext',
    '-ext', 'WixToolset.Util.wixext',
    '-out', (Join-Path $OutputDir "NVMeDriverPatcher-$version.msi")
)
Get-ChildItem -LiteralPath $OutputDir -Filter *.wixpdb | Remove-Item -Force

# SignPath refuses files whose product name or version differ, so catch that here, before the request.
$bad = @()
foreach ($exe in Get-ChildItem -LiteralPath $OutputDir -Filter *.exe) {
    $info = $exe.VersionInfo
    if ($info.ProductName -ne 'NVMe Driver Patcher' -or $info.ProductVersion -ne $version) {
        $bad += "$($exe.Name): '$($info.ProductName)' '$($info.ProductVersion)'"
    }
}
if ($bad) { throw "Product metadata SignPath would reject:`n$($bad -join "`n")" }
$files = @(Get-ChildItem -LiteralPath $OutputDir -File)
if ($files.Count -ne 9) { throw "Expected 8 executables and 1 MSI in $OutputDir, found $($files.Count): $($files.Name -join ', ')" }
$files | ForEach-Object { Write-Host ("{0,-45} {1,12:N0} bytes" -f $_.Name, $_.Length) }

if ($env:GITHUB_OUTPUT) {
    "version=$version" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
    "dir=$OutputDir" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8
}
