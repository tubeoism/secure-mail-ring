<#
.SYNOPSIS
  Removes the registry entries of one Secure Mail Ring add-in for the current user.
.DESCRIPTION
  Deletes only the keys that install-addin.ps1 wrote. The copied files are left in place under
  %LOCALAPPDATA%\Programs\SecureMailRing so that you can remove them yourself.
#>
[CmdletBinding()]
param([Parameter(Mandatory = $true)][ValidateSet('Spike', 'AddIn')][string] $Name)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AddinCatalog.ps1')
$info = $SmrCatalog[$Name]

[Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree("Software\Microsoft\Office\Outlook\Addins\$($info.ProgId)", $false)
foreach ($view in $SmrViews) {
    $root = Open-SmrUserRoot $view
    try {
        $root.DeleteSubKeyTree("Software\Classes\$($info.ProgId)", $false)
        $root.DeleteSubKeyTree("Software\Classes\CLSID\$($info.Clsid)", $false)
    }
    finally { $root.Close() }
}
Write-Host "Da go dang ky $($info.FriendlyName). Tep van con o $env:LOCALAPPDATA\Programs\SecureMailRing\$Name"
