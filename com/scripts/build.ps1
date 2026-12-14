<#
.SYNOPSIS
  Builds the spike and the add-in into com\out. Needs the .NET SDK 8 or newer (no Visual Studio,
  no .NET Framework targeting pack: reference assemblies come from NuGet).
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$projects = @{
    spike = 'src\SecureMailRing.Spike\SecureMailRing.Spike.csproj'
    addin = 'src\SecureMailRing.AddIn\SecureMailRing.AddIn.csproj'
}
foreach ($name in $projects.Keys) {
    $project = Join-Path $root $projects[$name]
    if (-not (Test-Path $project)) { continue }
    dotnet build $project -c Release -o (Join-Path $root "out\$name")
    if ($LASTEXITCODE -ne 0) { throw "Build $name loi" }
}
Write-Host "Xong. Ket qua trong $(Join-Path $root 'out')"
