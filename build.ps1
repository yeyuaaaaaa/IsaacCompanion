param([string]$OutputPath = (Join-Path $PSScriptRoot 'IsaacPanel.exe'))
$ErrorActionPreference = 'Stop'
$releaseInfo = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'src/Core/AssemblyInfo.cs'))
$releaseMatch = [regex]::Match($releaseInfo, 'public const string Version = "([0-9]+\.[0-9]+)"')
if (-not $releaseMatch.Success) { throw '无法读取程序集版本号。' }
$version = $releaseMatch.Groups[1].Value
$csc = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
function Invoke-IsaacHiddenCompiler {
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $csc
    $start.Arguments = ($args | ForEach-Object { '"' + ([string]$_).Replace('"','\"') + '"' }) -join ' '
    $start.WorkingDirectory = $PSScriptRoot
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.StandardOutputEncoding = [Text.Encoding]::UTF8
    $start.StandardErrorEncoding = [Text.Encoding]::UTF8
    $process = [Diagnostics.Process]::Start($start)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        $process.WaitForExit()
        if ($stdout.Result.Length -gt 0) { Write-Output $stdout.Result }
        if ($stderr.Result.Length -gt 0) { Write-Output $stderr.Result }
        if ($process.ExitCode -ne 0) { throw "Compilation failed ($($process.ExitCode))" }
    } finally { $process.Dispose() }
}
$compilerOptions = @(
    '/nologo'
    '/utf8output'
    '/warn:4'
    '/warnaserror+'
    '/target:winexe'
    '/optimize+'
    '/reference:System.Windows.Forms.dll'
    '/reference:System.Drawing.dll'
    '/reference:System.Net.Http.dll'
    '/reference:System.Web.Extensions.dll'
    '/reference:System.Security.dll'
    '/reference:System.IO.Compression.dll'
    '/reference:System.IO.Compression.FileSystem.dll'
    '/reference:System.Xml.Linq.dll'
    "/out:$OutputPath"
    "/win32icon:$PSScriptRoot\assets\DungeonCandle.ico"
    "/resource:$PSScriptRoot\assets\DungeonCandle.ico,DungeonCandle.ico"
    "/resource:$PSScriptRoot\data\catalog.tsv,catalog.tsv"
    "/resource:$PSScriptRoot\data\item_lookup.tsv,item_lookup.tsv"
    "/resource:$PSScriptRoot\bridge\main.lua,main.lua"
    "/resource:$PSScriptRoot\bridge\metadata.xml,metadata.xml"
    "/resource:$PSScriptRoot\docs\quick_guide.txt,quick_guide.txt"
    "/resource:$PSScriptRoot\data\item_quality.tsv,item_quality.tsv"
    "/resource:$PSScriptRoot\data\crafting.tsv,crafting.tsv"
    "/resource:$PSScriptRoot\data\pinyin.tsv,pinyin.tsv"
    "/resource:$PSScriptRoot\data\form_tags.tsv,form_tags.tsv"
    "/resource:$PSScriptRoot\data\pocket_objects.tsv,pocket_objects.tsv"
    "/resource:$PSScriptRoot\data\pocket_unlocks.tsv,pocket_unlocks.tsv"
    "/resource:$PSScriptRoot\data\challenges.tsv,challenges.tsv"
    "/resource:$PSScriptRoot\data\crafting_pools.tsv,crafting_pools.tsv"
)
$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName }
Invoke-IsaacHiddenCompiler @compilerOptions @sources
Write-Output "Build v$version succeeded: $OutputPath (0 errors, 0 warnings)"
