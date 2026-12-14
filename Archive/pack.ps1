param(
    [string]$GameModsDir = "E:\SteamLibrary\steamapps\common\TheLongDark\Mods",
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$archiveDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$outPath = Join-Path $archiveDir "StationeryPack.modcomponent"

$requiredDirs = @("auto-mapped", "blueprints", "bundle", "gear-spawns", "localizations")
foreach ($dir in $requiredDirs) {
    $fullDir = Join-Path $archiveDir $dir
    if (-not (Test-Path $fullDir)) {
        throw "Missing required ModComponent directory: $fullDir"
    }
}

$buildInfoPath = Join-Path $archiveDir "buildinfo.json"
if (-not (Test-Path $buildInfoPath)) {
    throw "Missing buildinfo.json at $buildInfoPath"
}

if (Test-Path $outPath) {
    Remove-Item $outPath -Force
}

$fs = [System.IO.File]::Create($outPath)
try {
    $zip = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create, $false)
    try {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip, $buildInfoPath, "buildinfo.json", [System.IO.Compression.CompressionLevel]::Optimal)

        foreach ($dir in $requiredDirs) {
            $fullDir = Join-Path $archiveDir $dir
            Get-ChildItem -Path $fullDir -File -Recurse | ForEach-Object {
                $rel = $_.FullName.Substring($archiveDir.Length + 1).Replace('\', '/')
                [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                    $zip, $_.FullName, $rel, [System.IO.Compression.CompressionLevel]::Optimal)
            }
        }
    }
    finally {
        $zip.Dispose()
    }
}
finally {
    $fs.Dispose()
}

$sizeKB = [Math]::Round((Get-Item $outPath).Length / 1KB, 1)
Write-Host "[StationeryPack] Packaged $outPath ($sizeKB KB)"

if ($Deploy -and (Test-Path $GameModsDir)) {
    $dest = Join-Path $GameModsDir "StationeryPack.modcomponent"
    Copy-Item $outPath $dest -Force
    Write-Host "[StationeryPack] Deployed to $dest"
}
