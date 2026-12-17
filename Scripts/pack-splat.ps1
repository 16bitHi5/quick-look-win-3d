$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root 'QuickLook.Plugin.SplatPreview.qlplugin'
$build = Join-Path $root 'SplatPreview\bin\Release'
if (-not (Test-Path -LiteralPath (Join-Path $build 'QuickLook.Plugin.SplatPreview.dll'))) { throw 'Build the splat plugin before packaging.' }
if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($output, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem -LiteralPath $build -File -Recurse | Where-Object { $_.Extension -notin '.pdb', '.xml' } | ForEach-Object {
        $entry = $_.FullName.Substring($build.Length).TrimStart('\').Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entry) | Out-Null
    }
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $root 'LICENSE'), 'LICENSE') | Out-Null
    foreach ($name in @('spark.txt', 'three.txt', 'webview2.txt', 'webview2-notice.txt')) {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $root "THIRD_PARTY_LICENSES\$name"), "THIRD_PARTY_LICENSES/$name") | Out-Null
    }
} finally { $archive.Dispose() }
Write-Output "Created $output"
