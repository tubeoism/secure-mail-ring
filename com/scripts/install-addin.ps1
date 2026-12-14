<#
.SYNOPSIS
  Installs one Secure Mail Ring add-in for the current Windows user only. No administrator rights.
.DESCRIPTION
  Copies the build output to %LOCALAPPDATA%\Programs\SecureMailRing\<Name>\<timestamp> (a new
  folder each time, so a reinstall works while Outlook holds the old DLL), then registers the COM
  class under HKCU\Software\Classes and the add-in under HKCU\Software\Microsoft\Office\Outlook\Addins.
  Close and reopen classic Outlook afterwards.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\install-addin.ps1 -Name Spike -Source ..\out\spike
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidateSet('Spike', 'AddIn')][string] $Name,
    [Parameter(Mandatory = $true)][string] $Source
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AddinCatalog.ps1')
$info = $SmrCatalog[$Name]

$sourceDll = Join-Path (Resolve-Path $Source) $info.Dll
if (-not (Test-Path $sourceDll)) { throw "Khong thay $($info.Dll) trong $Source" }

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$target = Join-Path $env:LOCALAPPDATA "Programs\SecureMailRing\$Name\$stamp"
New-Item -ItemType Directory -Force -Path $target | Out-Null
Get-ChildItem -Path (Split-Path $sourceDll) -File |
    Where-Object { $_.Extension -in '.dll', '.pdb', '.json', '.config' } |
    Copy-Item -Destination $target
# Files from a downloaded zip carry the internet zone mark; .NET refuses to load them from it.
Get-ChildItem -Path $target -File | Unblock-File

$dll = Join-Path $target $info.Dll
$assembly = [System.Reflection.AssemblyName]::GetAssemblyName($dll)
$codeBase = 'file:///' + ($dll -replace '\\', '/')
$version = $assembly.Version.ToString()

foreach ($view in $SmrViews) {
    $root = Open-SmrUserRoot $view
    try {
        $prog = $root.CreateSubKey("Software\Classes\$($info.ProgId)")
        $prog.SetValue('', $info.FriendlyName)
        $prog.CreateSubKey('CLSID').SetValue('', $info.Clsid)

        $clsid = $root.CreateSubKey("Software\Classes\CLSID\$($info.Clsid)")
        $clsid.SetValue('', $info.Class)
        $clsid.CreateSubKey('ProgId').SetValue('', $info.ProgId)
        $clsid.CreateSubKey('Implemented Categories\{62C8FE65-4EBB-45E7-B440-6E39B2CDBF29}') | Out-Null
        foreach ($sub in @('InprocServer32', "InprocServer32\$version")) {
            $k = $clsid.CreateSubKey($sub)
            if ($sub -eq 'InprocServer32') {
                $k.SetValue('', 'mscoree.dll')
                $k.SetValue('ThreadingModel', 'Both')
            }
            $k.SetValue('Class', $info.Class)
            $k.SetValue('Assembly', $assembly.FullName)
            $k.SetValue('RuntimeVersion', 'v4.0.30319')
            $k.SetValue('CodeBase', $codeBase)
        }
    }
    finally { $root.Close() }
}

$addin = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("Software\Microsoft\Office\Outlook\Addins\$($info.ProgId)")
$addin.SetValue('FriendlyName', $info.FriendlyName)
$addin.SetValue('Description', $info.Description)
$addin.SetValue('LoadBehavior', 3, [Microsoft.Win32.RegistryValueKind]::DWord)
$addin.Close()

Write-Host "Da cai $($info.FriendlyName) $version cho user hien tai."
Write-Host "Thu muc: $target"
Write-Host 'Dong han classic Outlook roi mo lai de nap add-in.'
