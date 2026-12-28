# Builds Uncap16.exe and puts everything a user needs into dist\Uncap16-<version>.zip, with its SHA-256 and the release notes next to it.
# GitHub runs the same script for a release, see .github\workflows\release.yml. Changes nothing on the laptop.
$ErrorActionPreference = 'Stop'; Set-Location $PSScriptRoot
cmd.exe /c "`"$PSScriptRoot\build.cmd`""; if ($LASTEXITCODE -ne 0) { throw 'The build failed' }
$version = (Get-Item Uncap16.exe).VersionInfo.FileVersion -replace '\.0$', ''; $name = "Uncap16-$version"; $dist = Join-Path $PSScriptRoot 'dist'; $dir = Join-Path $dist $name

# The notes are this version's part of the changelog
$log = [IO.File]::ReadAllText("$PSScriptRoot\CHANGELOG.md") -replace "`r", ''
$part = [regex]::Match($log, "(?ms)^## $([regex]::Escape($version)) [^\n]*\n(.*?)(?=^## |\z)").Groups[1].Value.Trim(); if (-not $part) { throw "CHANGELOG.md has no part for $version" }

if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
New-Item -ItemType Directory -Force "$dir\licenses" | Out-Null
Copy-Item Uncap16.exe, IntelMSR.bin, LpcACPIEC.bin, install.ps1, README.md, LICENSE $dir; Copy-Item licenses\* "$dir\licenses"
Compress-Archive -Path $dir -DestinationPath "$dist\$name.zip" -Force
$hash = (Get-FileHash "$dist\$name.zip" -Algorithm SHA256).Hash.ToLower()
$notes = @"
**For the GIGABYTE GAMING A16 CVH only. Use it at your own risk**, and read the [README](https://github.com/yehor-tk/Uncap16#readme) first.

$part

Download ``$name.zip`` below. Windows may warn about an unknown publisher, because the app is not signed. GitHub built it from the source code of this version.

SHA-256: ``$hash``
"@
[IO.File]::WriteAllText("$dist\notes.md", $notes); "$dist\$name.zip"
