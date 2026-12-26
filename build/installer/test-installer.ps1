<#
.SYNOPSIS
Installs RunnersDesk without a window, updates it while it runs and removes it again.
.DESCRIPTION
Made for a computer that is thrown away afterwards, such as that of the CI: it uses the real folders for program and data.
On a computer of your own, only a trial installer for one user is allowed. It keeps its data in a temporary folder, and somebody
has to press "Ohne Geräte starten" ("Start without devices") each of the two times RunnersDesk starts.
What needs somebody who looks at the screen is in docs/handtests/installer.md.
.PARAMETER Setup
The installer.
.PARAMETER Package
The unpacked package it was built from.
.PARAMETER For
Everyone (needs an administrator) or Me.
.PARAMETER Trial
The installer was built with -Trial.
#>
param(
    [Parameter(Mandatory)] [string] $Setup,
    [Parameter(Mandatory)] [string] $Package,
    [Parameter(Mandatory)] [ValidateSet('Everyone', 'Me')] [string] $For,
    [switch] $Trial
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$everyone = $For -eq 'Everyone'
if ($env:GITHUB_ACTIONS -ne 'true' -and (!$Trial -or $everyone)) {
    throw 'This would change the real RunnersDesk of this computer. Use a trial installer and -For Me.'
}

$Setup = (Resolve-Path $Setup).Path
$Package = (Resolve-Path $Package).Path
$version = [regex]::Match($Setup, 'RunnersDesk-(.+)-setup\.exe$').Groups[1].Value
$name = $Trial ? 'RunnersDesk Trial' : 'RunnersDesk'
$app = $everyone ? "$env:ProgramFiles\$name" : "$env:LOCALAPPDATA\Programs\$name"
$menu = "$([Environment]::GetFolderPath($everyone ? 'CommonPrograms' : 'Programs'))\$name.lnk"
$entry = "$($everyone ? 'HKLM:' : 'HKCU:')\Software\Microsoft\Windows\CurrentVersion\Uninstall\${name}_is1"
$work = (New-Item -ItemType Directory "$([IO.Path]::GetTempPath())\installer-test-$([guid]::NewGuid().ToString('N'))").FullName
$data = $Trial ? "$work\data" : "$($everyone ? $env:ProgramData : $env:LOCALAPPDATA)\RunnersDesk"
$port = 5197

<# Stops the test if something is not as it has to be. #>
function Confirm-That([string] $What, [bool] $IsSo) {
    if (!$IsSo) { throw "Failed: $What" }
    Write-Host "ok  $What"
}

<# Runs an installer or uninstaller to its end and returns its exit code. #>
function Invoke-Silently([string] $Program, [string[]] $Options) {
    $process = Start-Process $Program -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') + $Options) -PassThru
    # Without the handle, .NET forgets the exit code.
    [void] $process.Handle
    if (!$process.WaitForExit(120000)) {
        $process.Kill($true)
        throw "Failed: $Program still runs after two minutes."
    }
    $process.ExitCode
}

<# Every file below a folder with its hash, by its relative path. #>
function Get-Content-Of([string] $Folder) {
    $files = @{}
    Get-ChildItem $Folder -Recurse -File | ForEach-Object {
        $files[[IO.Path]::GetRelativePath($Folder, $_.FullName)] = (Get-FileHash $_.FullName).Hash
    }
    $files
}

<# The installed files are those of the package, no more and no less. #>
function Confirm-Program([string] $When) {
    $expected = Get-Content-Of "$Package\app"
    foreach ($file in 'LICENSE', 'LICENSING.md') { $expected[$file] = (Get-FileHash "$Package\$file").Hash }
    (Get-Content-Of "$Package\LICENSES").GetEnumerator() | ForEach-Object { $expected["LICENSES\$($_.Key)"] = $_.Value }
    if ($everyone) { $expected['shared-data'] = (Get-FileHash "$PSScriptRoot\shared-data").Hash }
    $found = Get-Content-Of $app
    # Those of the uninstaller
    @($found.Keys) -match '^unins000\.(exe|dat|msg)$' | ForEach-Object { $found.Remove($_) }
    $wrong = @(@($expected.Keys) + @($found.Keys) | Sort-Object -Unique | Where-Object { $expected[$_] -ne $found[$_] })
    Confirm-That "$When, the $($expected.Count) files are those of the package $($wrong | Select-Object -First 5)" (!$wrong -and $expected.Count -gt 100)
}

<# Starts the installed program and waits until it answers. #>
function Start-Installed {
    $options = @("--server:port=$port")
    if ($Trial) { $options += "--data=`"$data`"" }
    $process = Start-Process "$app\RunnersDesk.exe" -ArgumentList $options -PassThru
    [void] $process.Handle
    $status = $null
    foreach ($attempt in 1..60) {
        try { $status = Invoke-RestMethod "http://localhost:$port/api/status" -TimeoutSec 5; break } catch { Start-Sleep -Milliseconds 500 }
        if ($process.HasExited) { break }
    }
    $script:running = $process
    Confirm-That "RunnersDesk answers with version $version" ($null -ne $status -and $status.version -eq $version)
    foreach ($page in '', 't/', 'api/android-app') {
        Confirm-That "it serves /$page" ((Invoke-WebRequest "http://localhost:$port/$page").StatusCode -eq 200)
    }
    $process
}

<# Whether every user of the computer may change a file or folder. #>
function Test-Shared([string] $Path) {
    $users = [Security.Principal.SecurityIdentifier]::new('S-1-5-32-545')
    $modify = [Security.AccessControl.FileSystemRights]::Modify
    $rules = (Get-Acl $Path).GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])
    [bool] ($rules | Where-Object { $_.IdentityReference -eq $users -and $_.AccessControlType -eq 'Allow' -and ($_.FileSystemRights -band $modify) -eq $modify })
}

<# How many rules of the firewall let devices reach the installed program. #>
function Measure-FirewallRule {
    @(Get-NetFirewallRule -DisplayName RunnersDesk -ErrorAction SilentlyContinue |
        Where-Object { $_.Enabled -eq 'True' -and $_.Action -eq 'Allow' } |
        Get-NetFirewallApplicationFilter | Where-Object Program -EQ "$app\RunnersDesk.exe").Count
}

$running = $null
try {
    Confirm-That 'nothing is installed before' (!(Test-Path $app) -and !(Test-Path $entry) -and !(Test-Path "$data\runnersdesk.db"))

    Write-Host '--- install'
    $kind = $everyone ? '/ALLUSERS' : '/CURRENTUSER'
    $options = '/MERGETASKS=!desktopicon', "/LOG=`"$work\setup.log`""
    Confirm-That 'the installer succeeds' ((Invoke-Silently $Setup ($options + $kind)) -eq 0)
    Confirm-That "Windows lists version $version" ((Get-ItemProperty $entry).DisplayVersion -eq $version)
    Confirm-That 'it is in the start menu' (Test-Path $menu)
    Confirm-Program 'after installing'
    if (!$Trial) {
        # For one user, RunnersDesk asks for this when it starts, and here nobody would answer.
        if (!$everyone) { Start-Process "$app\RunnersDesk.exe" -ArgumentList '--allow-in-firewall' -Wait }
        Confirm-That 'the firewall lets devices in, by one rule' ((Measure-FirewallRule) -eq 1)
    }
    if ($everyone) {
        Confirm-That 'every user may change the folder of the data' (Test-Shared $data)
        Confirm-That 'it refuses to install for one user as well' ((Invoke-Silently $Setup '/CURRENTUSER') -ne 0)
    }

    Write-Host '--- start'
    $process = Start-Installed
    Confirm-That "the data is in $data" (Test-Path "$data\runnersdesk.db")
    if ($everyone) { Confirm-That 'every user may change the database' (Test-Shared "$data\runnersdesk.db") }

    Write-Host '--- update'
    # Web pages have another name in every version; those of the old one have to go.
    Set-Content "$app\wwwroot\old.js" 'old'
    # The kind is not named: the installer has to find it.
    Confirm-That 'the update succeeds' ((Invoke-Silently $Setup $options) -eq 0)
    Confirm-That 'it has closed the running program' ($process.WaitForExit(10000))
    Confirm-Program 'after the update'
    if (!$Trial) { Confirm-That 'there is still one rule in the firewall' ((Measure-FirewallRule) -eq 1) }
    $process = Start-Installed
    Confirm-That 'it cannot be removed while it runs' ((Invoke-Silently "$app\unins000.exe") -ne 0)
    Confirm-Program 'after the refusal'
    Stop-Process $process -Confirm:$false
    [void] $process.WaitForExit(10000)

    Write-Host '--- remove'
    Confirm-That 'removing succeeds' ((Invoke-Silently "$app\unins000.exe") -eq 0)
    # A copy of the uninstaller deletes the last files after the uninstaller has ended.
    foreach ($attempt in 1..40) { if (Test-Path $app) { Start-Sleep -Milliseconds 250 } }
    Confirm-That 'the program is gone' (!(Test-Path $app) -and !(Test-Path $entry) -and !(Test-Path $menu))
    Confirm-That 'the data is still there' (Test-Path "$data\runnersdesk.db")
    if ($everyone) { Confirm-That 'the rule in the firewall is gone' ((Measure-FirewallRule) -eq 0) }
}
catch {
    Write-Host "::error::Installer for ${For}: $_"
    foreach ($log in @(Get-ChildItem $work, "$data\logs" -Filter *.log -ErrorAction SilentlyContinue)) {
        Write-Host "--- $($log.FullName)"
        Get-Content $log.FullName -Tail 40
    }
    exit 1
}
finally {
    if ($running -and !$running.HasExited) { Stop-Process $running -Force -Confirm:$false }
}
