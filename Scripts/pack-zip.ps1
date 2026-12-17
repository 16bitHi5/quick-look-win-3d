$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root 'QuickLook.Plugin.Model3DViewer.qlplugin'
$build = Join-Path $root 'bin\Release'
if (-not (Test-Path -LiteralPath (Join-Path $build 'QuickLook.Plugin.Model3DViewer.dll'))) {
    throw 'Build the Release configuration before packaging.'
}
if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($output, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem -LiteralPath $build -File -Recurse | Where-Object {
        $_.Extension -notin '.pdb', '.xml' -and $_.Name -ne 'preview-workspace.txt'
    } | ForEach-Object {
        $entry = $_.FullName.Substring($build.Length).TrimStart('\').Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entry) | Out-Null
    }
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $root 'LICENSE'), 'LICENSE') | Out-Null
    $licenses = Join-Path $root 'THIRD_PARTY_LICENSES'
    Get-ChildItem -LiteralPath $licenses -File | ForEach-Object {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, ('THIRD_PARTY_LICENSES/' + $_.Name)) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Output "Created $output"
