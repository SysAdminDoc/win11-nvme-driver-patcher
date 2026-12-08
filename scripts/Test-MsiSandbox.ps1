# Test-MsiSandbox.ps1
# Destructive packaging smoke isolated in Windows Sandbox: installs the built MSI quietly, checks
# Program Files, the running watchdog service and the scheduled tasks, runs the installed CLI,
# repairs an install with files taken away, uninstalls, and rejects anything left behind. With
# -UpgradeFromMsiPath it puts an older release on first and installs the built MSI over it, which
# is the route most users take. Nothing touches the host: the MSI folder is mapped read-only and
# the guest powers off when it finishes.
#
# Needs an x64 Windows 11 host (Pro, Enterprise or Education) with the Windows Sandbox feature
# turned on (Containers-DisposableClientVM). Without it the script fails fast with a message.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$MsiPath,
    # An older release's MSI. When given, the guest installs it first and upgrades over it.
    [string]$UpgradeFromMsiPath,
    [ValidateRange(120, 1800)] [int]$TimeoutSeconds = 900
)

$ErrorActionPreference = 'Stop'

# Resolved to System32 rather than looked up on $PATH: this script may run elevated, so an earlier
# $PATH entry holding a WindowsSandbox.exe would be launched with administrator rights.
$systemDir = [Environment]::GetFolderPath([Environment+SpecialFolder]::System)
$sandboxExe = Join-Path $systemDir 'WindowsSandbox.exe'
if (-not (Test-Path -LiteralPath $sandboxExe -PathType Leaf)) {
    throw 'Windows Sandbox is unavailable. Enable the Containers-DisposableClientVM feature, restart, and rerun this smoke.'
}
if (-not [Environment]::Is64BitOperatingSystem) {
    throw 'The MSI smoke needs an x64 Windows host.'
}

$msi = (Resolve-Path -LiteralPath $MsiPath).Path
if ([IO.Path]::GetExtension($msi) -ne '.msi') { throw "MsiPath must point at an .msi file: $msi" }
$msiName = [IO.Path]::GetFileName($msi)
$expectedVersion = ''
if ($msiName -match '^NVMeDriverPatcher-(?<v>\d+\.\d+\.\d+)\.msi$') { $expectedVersion = $Matches['v'] }

$previousMsi = ''
$previousMsiName = ''
if ($UpgradeFromMsiPath) {
    $previousMsi = (Resolve-Path -LiteralPath $UpgradeFromMsiPath).Path
    if ([IO.Path]::GetExtension($previousMsi) -ne '.msi') { throw "UpgradeFromMsiPath must point at an .msi file: $previousMsi" }
    $previousMsiName = [IO.Path]::GetFileName($previousMsi)
    if ($previousMsiName -eq $msiName) { throw "The MSI to upgrade from has the same file name as the MSI under test: $msiName" }
}

$workspace = Join-Path $env:TEMP "NVMeDriverPatcher.MsiSmoke.$([Guid]::NewGuid().ToString('N'))"
$inputDir = Join-Path $workspace 'input'
$guestDir = Join-Path $workspace 'guest'
New-Item -ItemType Directory -Path $inputDir, $guestDir | Out-Null
$resultPath = Join-Path $guestDir 'result.json'
$guestLogPath = Join-Path $guestDir 'guest.log'

# The guest script is a literal here-string: the host never expands it, and it never runs here.
$bootstrapBody = @'
$ErrorActionPreference = 'Stop'
$inputRoot = 'C:\NVMeMsiInput'
$outRoot = 'C:\NVMeMsiSmoke'
$logPath = Join-Path $outRoot 'guest.log'
$result = [ordered]@{ Success = $false; Steps = @(); Error = $null }

# Every tool by absolute path; the guest is a clean image, but the habit is the point.
$sys32 = Join-Path $env:SystemRoot 'System32'
$msiexec = Join-Path $sys32 'msiexec.exe'
$schtasks = Join-Path $sys32 'schtasks.exe'
$shutdownExe = Join-Path $sys32 'shutdown.exe'
$installDir = Join-Path $env:ProgramFiles 'NVMe Driver Patcher'
$cliExe = Join-Path $installDir 'NVMeDriverPatcher.Cli.exe'
$serviceName = 'NVMeDriverPatcherWatchdog'
$taskNames = @('SysAdminDoc\NVMePatcher\BootVerify', 'SysAdminDoc\NVMePatcher\WatchdogSweep')
$startMenuDir = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\NVMe Driver Patcher'

function Write-Step {
    param([string]$Name, [int]$ExitCode, [string]$Output)
    $script:result.Steps += [ordered]@{ Name = $Name; ExitCode = $ExitCode; Output = $Output }
    Add-Content -LiteralPath $logPath -Value ("[{0}] {1} exit={2} {3}" -f (Get-Date -Format 'HH:mm:ss'), $Name, $ExitCode, $Output)
}

function Invoke-Step {
    param([string]$Name, [string]$Exe, [string[]]$Arguments, [int[]]$OkExit = @(0))
    # Windows PowerShell 5.1 turns native stderr into a terminating error under Stop; the exit
    # code is the verdict here, so let the output through.
    $ErrorActionPreference = 'Continue'
    $output = (& $Exe @Arguments 2>&1 | Out-String).Trim()
    $exit = $LASTEXITCODE
    Write-Step $Name $exit $output
    if ($OkExit -notcontains $exit) { throw "$Name failed with exit $exit" }
    return $output
}

# The four programs are in Program Files and the watchdog service is up. $What names the step
# ("install", "repair") in the result and in the failure text. -NoService checks a default-feature
# install instead: the three programs, and no watchdog service registered. -Folder names where an
# older release put its programs.
function Test-InstalledLayout {
    param([string]$What, [switch]$NoService, [string]$Folder = $installDir)
    $files = @('NVMeDriverPatcher.exe', 'NVMeDriverPatcher.Cli.exe', 'NVMeDriverPatcher.Tray.exe')
    if (-not $NoService) { $files += 'NVMeDriverPatcher.Watchdog.exe' }
    foreach ($file in $files) {
        if (-not (Test-Path -LiteralPath (Join-Path $Folder $file) -PathType Leaf)) {
            throw "$Folder is missing $file after $What."
        }
    }
    Write-Step "program-files $What" 0 $Folder

    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($NoService) {
        if ($service) { throw "The watchdog service is registered after $What, which asked for default features only." }
        Write-Step "service-absent $What" 0 $serviceName
        return
    }
    if (-not $service) { throw "The watchdog service is not registered after $What." }
    # The MSI starts the service and waits for it, so anything but Running means it died since.
    if ($service.Status -ne 'Running') { throw "The watchdog service is $($service.Status) after $What." }
    Write-Step "service-running $What" 0 ("{0} {1}" -f $service.Name, $service.Status)
}

try {
    New-Item -ItemType Directory -Path $outRoot -Force | Out-Null
    $msiPath = Join-Path $inputRoot $msiName
    if (-not (Test-Path -LiteralPath $msiPath -PathType Leaf)) { throw 'No MSI was mapped into the sandbox.' }
    if (Test-Path -LiteralPath $installDir) { throw 'The clean sandbox already has an install folder.' }

    $installArgs = @('/i', $msiPath, '/qn', '/norestart', '/l*v', (Join-Path $outRoot 'install.log'))
    if ($previousMsiName) {
        # Upgrade route: the older release goes on first with its default features, which is what
        # every real 5.x install has. 5.1.0 through 5.7.0 roll back (1603) when the watchdog service
        # feature is asked for, so ADDLOCAL=ALL can't be the baseline.
        $previousMsiPath = Join-Path $inputRoot $previousMsiName
        if (-not (Test-Path -LiteralPath $previousMsiPath -PathType Leaf)) { throw 'The MSI to upgrade from was not mapped into the sandbox.' }
        Invoke-Step 'install-previous' $msiexec @('/i', $previousMsiPath, '/qn', '/norestart', '/l*v', (Join-Path $outRoot 'install-previous.log')) @(0, 3010) | Out-Null
        # Releases through 5.6.0 were x86 packages, so their ProgramFiles64Folder resolved to
        # Program Files (x86). Look for the older release in both.
        $previousDir = @($installDir, (Join-Path ${env:ProgramFiles(x86)} 'NVMe Driver Patcher')) |
            Where-Object { Test-Path -LiteralPath (Join-Path $_ 'NVMeDriverPatcher.exe') -PathType Leaf } |
            Select-Object -First 1
        if (-not $previousDir) { throw 'The older release installed, but its programs are in neither Program Files folder.' }
        Test-InstalledLayout 'install-previous' -NoService -Folder $previousDir
        Invoke-Step 'cli-version-previous' (Join-Path $previousDir 'NVMeDriverPatcher.Cli.exe') @('version') | Out-Null
        # The upgrade asks for no features: it has to carry the old install's features over by itself.
    }
    else {
        # ADDLOCAL=ALL turns on the opt-in watchdog service feature too.
        $installArgs += 'ADDLOCAL=ALL'
    }

    # 3010 = reboot wanted, fine.
    Invoke-Step 'install' $msiexec $installArgs @(0, 3010) | Out-Null
    if ($previousMsiName) {
        Test-InstalledLayout 'install' -NoService
        # Then the service goes on the way the docs tell an existing install to add it.
        Invoke-Step 'add-watchdog-feature' $msiexec @('/i', $msiPath, '/qn', '/norestart', 'ADDLOCAL=WatchdogService', '/l*v', (Join-Path $outRoot 'add-watchdog-feature.log')) @(0, 3010) | Out-Null
        Test-InstalledLayout 'add-watchdog-feature'
    }
    else {
        Test-InstalledLayout 'install'
    }

    $version = Invoke-Step 'cli-version' $cliExe @('version')
    if ($version -notmatch 'NVMe Driver Patcher CLI v\d+\.\d+\.\d+') { throw "Installed CLI answered unexpectedly: $version" }
    if ($expectedVersion -and $version -notmatch [regex]::Escape("v$expectedVersion")) {
        throw "Installed CLI reports '$version', expected v$expectedVersion."
    }

    if ($previousMsiName) {
        # An upgrade that didn't remove the old release leaves two entries in Apps and two sets of files.
        $products = @(Get-ChildItem -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall' |
            ForEach-Object { Get-ItemProperty -LiteralPath $_.PSPath } |
            Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -eq 'NVMe Driver Patcher' })
        $productVersions = ($products | ForEach-Object { $_.DisplayVersion }) -join ', '
        if ($products.Count -ne 1) { throw "Expected one installed product after the upgrade, found $($products.Count) ($productVersions)." }
        Write-Step 'upgrade-single-product' 0 $productVersions

        # The old release's own uninstall removes only what it installed, so anything its programs
        # made in its folder has to go with the upgrade too.
        if ($previousDir -ne $installDir) {
            if (Test-Path -LiteralPath $previousDir) {
                $left = @(Get-ChildItem -LiteralPath $previousDir -Recurse -Force | ForEach-Object { $_.FullName })
                throw "The upgrade left the old install folder behind: $previousDir ($($left -join ', '))"
            }
            Write-Step 'previous-folder-removed' 0 $previousDir
        }
    }

    # The MSI doesn't register the scheduled tasks; the CLI does, so prove that route end to end.
    Invoke-Step 'register-tasks' $cliExe @('register-tasks') | Out-Null
    foreach ($task in $taskNames) {
        Invoke-Step "task-present $task" $schtasks @('/Query', '/TN', $task) | Out-Null
    }
    Invoke-Step 'unregister-tasks' $cliExe @('unregister-tasks') | Out-Null

    # Repair, the way Apps > Modify > Repair runs it (/fomus). The service is stopped first so the
    # files it holds open can go: the CLI, a data file and two of the libraries beside the programs
    # (there are none in a single-file layout). The repair has to put every one back and leave the
    # service running again.
    Stop-Service -Name $serviceName -Force
    $removed = @($cliExe, (Join-Path $installDir 'compat.json'))
    $removed += @(Get-ChildItem -LiteralPath $installDir -Filter '*.dll' -File | Sort-Object Name | Select-Object -First 2 | ForEach-Object { $_.FullName })
    foreach ($path in $removed) { Remove-Item -LiteralPath $path -Force }
    Invoke-Step 'repair' $msiexec @('/fomus', $msiPath, '/qn', '/norestart', '/l*v', (Join-Path $outRoot 'repair.log')) @(0, 3010) | Out-Null
    $notRestored = @($removed | Where-Object { -not (Test-Path -LiteralPath $_ -PathType Leaf) })
    if ($notRestored.Count -gt 0) { throw "Repair did not put back: $($notRestored -join ', ')" }
    Write-Step 'repair-restored' 0 (($removed | ForEach-Object { Split-Path $_ -Leaf }) -join ', ')
    Test-InstalledLayout 'repair'
    Invoke-Step 'cli-version-repaired' $cliExe @('version') | Out-Null

    Invoke-Step 'uninstall' $msiexec @('/x', $msiPath, '/qn', '/norestart', '/l*v', (Join-Path $outRoot 'uninstall.log')) @(0, 3010) | Out-Null

    $residue = @()
    if (Test-Path -LiteralPath $installDir) { $residue += $installDir }
    if (Test-Path -LiteralPath $startMenuDir) { $residue += $startMenuDir }
    if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) { $residue += "service $serviceName" }
    foreach ($task in $taskNames) {
        $queryOutput = Invoke-Step "task-gone $task" $schtasks @('/Query', '/TN', $task) @(0, 1)
        if ($LASTEXITCODE -eq 0) { $residue += "task $task" }
    }
    Write-Step 'residue-check' 0 ($residue -join '; ')
    if ($residue.Count -gt 0) { throw "Left behind after uninstall: $($residue -join ', ')" }

    $result.Success = $true
}
catch {
    $result.Error = $_.Exception.Message
    Add-Content -LiteralPath $logPath -Value ("[error] {0}" -f $_.Exception.Message)
}
finally {
    $result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $outRoot 'result.json') -Encoding UTF8
    & $shutdownExe /s /t 0 /f | Out-Null
}
'@

try {
    Copy-Item -LiteralPath $msi -Destination (Join-Path $inputDir $msiName)
    if ($previousMsi) { Copy-Item -LiteralPath $previousMsi -Destination (Join-Path $inputDir $previousMsiName) }
    # MSI file names can hold an apostrophe; double it for the single-quoted guest strings.
    $bootstrap = "`$expectedVersion = '$expectedVersion'`r`n" +
        "`$msiName = '$($msiName -replace "'", "''")'`r`n" +
        "`$previousMsiName = '$($previousMsiName -replace "'", "''")'`r`n" +
        $bootstrapBody
    Set-Content -LiteralPath (Join-Path $guestDir 'bootstrap.ps1') -Value $bootstrap -Encoding UTF8

    $escapedInput = [System.Security.SecurityElement]::Escape($inputDir)
    $escapedGuest = [System.Security.SecurityElement]::Escape($guestDir)
    $wsb = @"
<Configuration>
  <Networking>Disable</Networking>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$escapedInput</HostFolder>
      <SandboxFolder>C:\NVMeMsiInput</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$escapedGuest</HostFolder>
      <SandboxFolder>C:\NVMeMsiSmoke</SandboxFolder>
      <ReadOnly>false</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\NVMeMsiSmoke\bootstrap.ps1</Command>
  </LogonCommand>
</Configuration>
"@
    $wsbPath = Join-Path $workspace 'msi-smoke.wsb'
    Set-Content -LiteralPath $wsbPath -Value $wsb -Encoding UTF8
    $sandbox = Start-Process -FilePath $sandboxExe -ArgumentList "`"$wsbPath`"" -PassThru

    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while (-not (Test-Path -LiteralPath $resultPath) -and [DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Seconds 2
    }
    if (-not (Test-Path -LiteralPath $resultPath)) {
        if (-not $sandbox.HasExited) { Stop-Process -Id $sandbox.Id -Force -ErrorAction SilentlyContinue }
        throw "Windows Sandbox MSI smoke timed out after $TimeoutSeconds seconds."
    }

    if (Test-Path -LiteralPath $guestLogPath) {
        Write-Host '--- guest log ---'
        Get-Content -LiteralPath $guestLogPath | ForEach-Object { Write-Host $_ }
        Write-Host '--- end guest log ---'
    }
    $result = Get-Content -Raw -LiteralPath $resultPath | ConvertFrom-Json
    if (-not $result.Success) {
        $steps = $result.Steps | ForEach-Object { "$($_.Name)=$($_.ExitCode)" }
        throw "Windows Sandbox MSI smoke failed: $($result.Error) (steps: $($steps -join ', '))"
    }
    $route = if ($previousMsi) { "upgrade over $previousMsiName" } else { 'install' }
    Write-Host "Windows Sandbox MSI smoke passed: $route, running watchdog service, installed CLI version, scheduled tasks, repair, uninstall, and no files, service or task left behind." -ForegroundColor Green
}
finally {
    try { Remove-Item -LiteralPath $workspace -Recurse -Force -ErrorAction SilentlyContinue } catch { }
}
