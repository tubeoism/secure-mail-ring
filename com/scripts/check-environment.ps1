<#
.SYNOPSIS
  Gate G1/G2 environment check for Secure Mail Ring on this machine. Reads only; changes nothing.
.DESCRIPTION
  Reports the Outlook build and bitness, whether new Outlook is installed or switched on, the
  .NET Framework release, Office policies that can block add-ins, and whether this session runs
  with administrator rights. Writes the same text to
  %LOCALAPPDATA%\SecureMailRing\spike\environment.txt. No user name, mail address or machine
  name is collected.
#>
$ErrorActionPreference = 'Continue'
$lines = New-Object System.Collections.Generic.List[string]
function Add-Line([string] $text) { $lines.Add($text); Write-Host $text }
function Get-Value($path, $name) {
    try { (Get-ItemProperty -Path $path -Name $name -ErrorAction Stop).$name } catch { $null }
}
function Show-Policy([string] $path) {
    if (Test-Path $path) {
        $item = Get-ItemProperty -Path $path
        $names = $item.PSObject.Properties | Where-Object { $_.Name -notlike 'PS*' }
        if ($names) { foreach ($p in $names) { Add-Line ("    {0}\{1} = {2}" -f $path, $p.Name, $p.Value) } }
        else { Add-Line "    $path (khoa ton tai, khong co gia tri)" }
    }
}

Add-Line "Secure Mail Ring - kiem tra moi truong ($(Get-Date -Format 'yyyy-MM-dd HH:mm'))"
$os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue
if ($os) { Add-Line "Windows: $($os.Caption) build $($os.BuildNumber)" }

Add-Line ''
Add-Line '[G1] Outlook'
$c2r = 'HKLM:\SOFTWARE\Microsoft\Office\ClickToRun\Configuration'
if (Test-Path $c2r) {
    Add-Line "  Microsoft 365 / Click-to-Run: phien ban $(Get-Value $c2r 'VersionToReport'), nen tang $(Get-Value $c2r 'Platform')"
    Add-Line "  San pham: $(Get-Value $c2r 'ProductReleaseIds')"
    $channel = Get-Value $c2r 'UpdateChannel'
    if (-not $channel) { $channel = Get-Value $c2r 'CDNBaseUrl' }
    Add-Line "  Kenh cap nhat: $channel"
}
$bitness = Get-Value 'HKLM:\SOFTWARE\Microsoft\Office\16.0\Outlook' 'Bitness'
if ($bitness) { Add-Line "  Outlook bitness: $bitness" }
$appPath = Get-Value 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\OUTLOOK.EXE' '(default)'
if ($appPath -and (Test-Path $appPath)) {
    Add-Line "  OUTLOOK.EXE (classic): $((Get-Item $appPath).VersionInfo.FileVersion)"
} else {
    Add-Line '  OUTLOOK.EXE (classic): KHONG TIM THAY'
}
$newOutlook = Get-AppxPackage -Name 'Microsoft.OutlookForWindows' -ErrorAction SilentlyContinue
Add-Line ("  New Outlook (olk.exe) da cai: " + $(if ($newOutlook) { "co, $($newOutlook.Version)" } else { 'khong' }))
$toggle = Get-Value 'HKCU:\Software\Microsoft\Office\16.0\Outlook\Preferences' 'UseNewOutlook'
Add-Line ("  Cong tac 'Try the new Outlook' (UseNewOutlook): " + $(if ($null -eq $toggle) { 'chua dat' } else { $toggle }))
$running = Get-Process -Name OUTLOOK, olk -ErrorAction SilentlyContinue | Select-Object -ExpandProperty ProcessName -Unique
Add-Line ("  Dang chay: " + $(if ($running) { $running -join ', ' } else { 'khong co' }))

Add-Line ''
Add-Line '[G2] .NET Framework'
$release = Get-Value 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' 'Release'
$label = if ($release -ge 533320) { '4.8.1 tro len - DAT' } elseif ($release -ge 528040) { '4.8 - can 4.8.1' } else { 'cu hon 4.8 - KHONG DAT' }
Add-Line "  Release $release ($label)"

Add-Line ''
Add-Line '[G2] Chinh sach Office co the chan add-in (trong = khong co chinh sach)'
foreach ($hive in 'HKCU:', 'HKLM:') {
    foreach ($sub in 'Outlook\Resiliency', 'Outlook\Resiliency\AddinList', 'Outlook\Security', 'Outlook\Options\General', 'Outlook\Preferences', 'Common\Security') {
        Show-Policy "$hive\Software\Policies\Microsoft\Office\16.0\$sub"
    }
}
$disabled = 'HKCU:\Software\Microsoft\Office\16.0\Outlook\Resiliency\DisabledItems'
if (Test-Path $disabled) {
    $count = ((Get-Item $disabled).Property | Measure-Object).Count
    Add-Line "  Outlook da tung tu tat add-in (DisabledItems): $count muc"
}

Add-Line ''
Add-Line '[G2] Quyen va bao ve he thong'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
Add-Line ("  Phien PowerShell dang chay voi quyen admin: " + $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator))
try {
    $mp = Get-MpPreference -ErrorAction Stop
    $asr = @($mp.AttackSurfaceReductionRules_Ids).Count
    Add-Line "  Defender ASR: $asr quy tac duoc cau hinh"
} catch { Add-Line '  Defender ASR: khong doc duoc (binh thuong voi user khong admin)' }
foreach ($name in 'SecureMailRing.Spike', 'SecureMailRing.AddIn') {
    $lb = Get-Value "HKCU:\Software\Microsoft\Office\Outlook\Addins\$name" 'LoadBehavior'
    if ($null -ne $lb) { Add-Line "  $name LoadBehavior = $lb (3 = dang nap, 2 = Outlook da tat)" }
}

$folder = Join-Path $env:LOCALAPPDATA 'SecureMailRing\spike'
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$out = Join-Path $folder 'environment.txt'
$lines | Set-Content -Path $out -Encoding UTF8
Write-Host ''
Write-Host "Da ghi bao cao vao $out"
