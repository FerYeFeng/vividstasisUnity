param([string]$Output = 'E:/UnityDLProject/Android')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
$sourceRoot=Join-Path (Split-Path -Parent $PSScriptRoot) 'Assets/StreamingAssets'
$sourceRoot=[IO.Path]::GetFullPath($sourceRoot)
$files=Get-ChildItem -LiteralPath $sourceRoot -Recurse -File |
    Where-Object {$_.Extension -ne '.meta'} | Sort-Object FullName
$inventory=$files | ForEach-Object {
    $_.FullName.Substring($sourceRoot.Length+1).Replace('\','/')+'|'+$_.Length+'|'+$_.LastWriteTimeUtc.Ticks
}
$sha=[Security.Cryptography.SHA256]::Create()
try { $version=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(
    ($inventory -join "`n"))))).Replace('-','').ToLowerInvariant() } finally {$sha.Dispose()}
$total=($files | Measure-Object Length -Sum).Sum
$manifest=@{version=$version;bytes=$total;files=$files.Count} | ConvertTo-Json -Compress
[IO.Directory]::CreateDirectory($Output) | Out-Null
$resource=Join-Path (Split-Path -Parent $PSScriptRoot) 'Assets/Resources'
[IO.Directory]::CreateDirectory($resource) | Out-Null
[IO.File]::WriteAllText((Join-Path $resource 'AndroidContentVersion.txt'),$version)
$destination=Join-Path $Output 'vividstasis-content.zip'
$stream=[IO.File]::Create($destination+'.partial')
$zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
try {
    $entry=$zip.CreateEntry('.vivid-content.json',[IO.Compression.CompressionLevel]::Optimal)
    $writer=[IO.StreamWriter]::new($entry.Open(),[Text.UTF8Encoding]::new($false))
    try {$writer.Write($manifest)} finally {$writer.Dispose()}
    $count=0
    foreach($file in $files) {
        $relative=$file.FullName.Substring($sourceRoot.Length+1).Replace('\','/')
        $compression=if($file.Extension -in @('.ogg','.mp4','.png','.jpg','.zip','.osk')) {
            [IO.Compression.CompressionLevel]::NoCompression
        } else { [IO.Compression.CompressionLevel]::Optimal }
        $entry=$zip.CreateEntry($relative,$compression)
        $input=[IO.File]::OpenRead($file.FullName)
        $outputStream=$entry.Open()
        try {$input.CopyTo($outputStream,1048576)} finally {$outputStream.Dispose();$input.Dispose()}
        if((++$count)%1000 -eq 0) { Write-Output "$count / $($files.Count)" }
    }
} finally {$zip.Dispose();$stream.Dispose()}
Move-Item -LiteralPath ($destination+'.partial') -Destination $destination -Force
Write-Output "CONTENT_PACKAGE_SUCCESS $destination ($total bytes, $($files.Count) files)"
