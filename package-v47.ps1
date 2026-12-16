$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$exe = Join-Path (Split-Path $root) 'IsaacCompanion.exe'
& "$root/build.ps1" -OutputPath $exe
if ([Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion -ne '4.7.0.0') { throw 'Unexpected version' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dest = Join-Path (Split-Path $root) 'IsaacCompanion_v4.7_Portable.zip'
$files = @{'IsaacCompanion.exe'=$exe}
foreach ($n in 'START-HERE.txt','quick_guide.txt','ZAMIELL-LICENSE','zh-ref-LICENSE','zh-ref-THIRD_PARTY_NOTICES.md') { $files[$n] = Join-Path $root $n }
foreach ($n in 'metadata.xml','main.lua') { $files["Bridge/$n"] = Join-Path $root $n }
foreach ($n in 'catalog','item_lookup','item_quality','crafting','pinyin','form_tags','pocket_objects','pocket_unlocks','challenges','crafting_pools') { $files["Defaults/$n.tsv"] = Join-Path $root "$n.tsv" }
$temp = "$dest.$([guid]::NewGuid()).tmp"
$zip = [IO.Compression.ZipFile]::Open($temp,'Create')
try { foreach ($n in ($files.Keys | Sort-Object)) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$files[$n],$n) } } finally { $zip.Dispose() }
$zip = [IO.Compression.ZipFile]::OpenRead($temp)
try {
 if ($zip.Entries.Count -ne $files.Count) { throw 'File count mismatch' }
 foreach ($e in $zip.Entries) {
   $n = $e.FullName
   if (!$files.ContainsKey($n)) { throw $n }
   $stream = $e.Open()
   try { if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $files[$n]).Hash) { throw $n } } finally { $stream.Dispose() }
   Write-Output "$n $($e.Length)"
 }
} finally { $zip.Dispose() }
Move-Item -LiteralPath $temp -Destination $dest -Force
(Get-FileHash $dest).Hash
