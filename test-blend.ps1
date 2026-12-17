$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore
$outputDir = Join-Path $PSScriptRoot 'bin\Release'
Add-Type @'
using System;
using System.IO;
using System.Reflection;
public static class TestResolver {
    public static string Dir;
    public static void Install(string dir) { Dir = dir; AppDomain.CurrentDomain.AssemblyResolve += Resolve; }
    public static Assembly Resolve(object sender, ResolveEventArgs args) {
        var path = Path.Combine(Dir, new AssemblyName(args.Name).Name + ".dll");
        return File.Exists(path) ? Assembly.LoadFrom(path) : null;
    }
}
'@
[TestResolver]::Install($outputDir)
foreach ($dependency in @('System.Runtime.CompilerServices.Unsafe.dll', 'System.Buffers.dll', 'System.Memory.dll', 'System.Threading.Tasks.Extensions.dll')) {
    [System.Reflection.Assembly]::LoadFrom((Join-Path $outputDir $dependency)) | Out-Null
}
[System.Reflection.Assembly]::LoadFrom((Join-Path $outputDir 'ZstdSharp.dll')) | Out-Null
$assembly = [System.Reflection.Assembly]::LoadFrom((Join-Path $outputDir 'QuickLook.Plugin.Model3DViewer.dll'))
$method = $assembly.GetType('QuickLook.Plugin.Model3DViewer.BlendPreview').GetMethod('ReadEmbeddedPreview', [System.Reflection.BindingFlags]'Static,NonPublic')

foreach ($modern in @($false, $true)) {
    $stream = [System.IO.MemoryStream]::new()
    $writer = [System.IO.BinaryWriter]::new($stream)
    if ($modern) { $writer.Write([Text.Encoding]::ASCII.GetBytes('BLENDER17-01v0500')) }
    else { $writer.Write([Text.Encoding]::ASCII.GetBytes('BLENDER-v400')) }
    $writer.Write([Text.Encoding]::ASCII.GetBytes('TEST'))
    if ($modern) {
        $writer.Write([int]0); $writer.Write([long]0); $writer.Write([long]24); $writer.Write([long]1)
    } else {
        $writer.Write([int]24); $writer.Write([long]0); $writer.Write([int]0); $writer.Write([int]1)
    }
    $writer.Write([int]2); $writer.Write([int]2)
    $writer.Write([byte[]](255,0,0,255, 0,255,0,255, 0,0,255,255, 255,255,255,255))
    $bytes = $stream.ToArray()
    foreach ($format in @('raw', 'gzip', 'zstd')) {
        $path = Join-Path $PSScriptRoot ("test-$modern-$format.blend")
        $output = [System.IO.File]::Create($path)
        if ($format -eq 'gzip') { $compressor = [System.IO.Compression.GZipStream]::new($output, [System.IO.Compression.CompressionMode]::Compress) }
        elseif ($format -eq 'zstd') { $compressor = [ZstdSharp.CompressionStream]::new($output, 3) }
        else { $compressor = $output }
        $compressor.Write($bytes, 0, $bytes.Length)
        $compressor.Dispose(); $output.Dispose()
        $argsForMethod = [object[]]::new(1)
        $argsForMethod[0] = [string]$path
        $image = $method.Invoke($null, $argsForMethod)
        if ($null -eq $image -or $image.PixelWidth -ne 2 -or $image.PixelHeight -ne 2) { throw "Preview extraction failed: $modern $format" }
        Remove-Item -LiteralPath $path
        Write-Output "Passed: modern=$modern compression=$format"
    }
    $writer.Dispose(); $stream.Dispose()
}
