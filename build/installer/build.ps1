<#
.SYNOPSIS
Builds the installer for Windows out of the unpacked package for Windows (ADR 0046).
.DESCRIPTION
Needs Inno Setup 6.7 or newer. The version is that of the package, so both always hold the same program.
.PARAMETER Package
Folder that make-packages.sh puts into the ZIP, for example RunnersDesk-1.2.0-win-x64.
.PARAMETER Out
Folder for RunnersDesk-<version>-setup.exe.
.PARAMETER Trial
Builds an installer that stands next to a real installation, never for a release (see RunnersDesk.iss).
#>
param(
    [Parameter(Mandatory)] [string] $Package,
    [Parameter(Mandatory)] [string] $Out,
    [switch] $Trial
)
$ErrorActionPreference = 'Stop'

$Package = (Resolve-Path $Package).Path
if ((Split-Path $Package -Leaf) -notmatch '^RunnersDesk-(\d+\.\d+\.\d+(-[a-z]+\d+)?)-win-x64$') {
    throw "$Package is not named like a package for Windows."
}
$version = $Matches[1]

# On the path, for all users or only for this one.
$compiler = @(
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (!$compiler) { throw 'Inno Setup 6 is missing.' }

$Out = (New-Item -ItemType Directory -Force $Out).FullName
$options = "/DVersion=$version", "/DPackage=$Package", "/O$Out"
if ($Trial) { $options += '/DTrial= Trial' }
# Its warnings are for people; whoever calls this gets only the file.
& $compiler /Q @options "$PSScriptRoot\RunnersDesk.iss" | Out-Host
if ($LASTEXITCODE) { throw "Inno Setup ended with code $LASTEXITCODE." }

Get-Item "$Out\RunnersDesk-$version-setup.exe"
