$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$root = 'E:\Documents\Codex\2026-10-12\ban\work'
$managed = Join-Path $root 'UnityAudit\Build\VividStasisUnity_Data\Managed'
$unity = 'D:\Program Files\Unity\6000.0.71f1\Editor\Data'
$python = 'C:\Users\20492\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'
foreach ($tool in @('import_betweenspace_maps.py', 'verify_betweenspace_maps.py')) {
    & $python (Join-Path $PSScriptRoot $tool)
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$rsp = Join-Path $root 'offline-check\compile.rsp'
$existing = Get-Content -LiteralPath $rsp
$extra = Get-ChildItem -LiteralPath (Join-Path $project 'Assets\Scripts') -Filter '*.cs' |
    Where-Object { $existing -notcontains ('"' + $_.FullName + '"') -and
        $existing -notcontains ('"' + $_.FullName.Replace('\','/') + '"') } |
    ForEach-Object { $_.FullName }
& "$unity\NetCoreRuntime\dotnet.exe" "$unity\DotNetSdkRoslyn\csc.dll" /noconfig /nowarn:0649,0169 "@$rsp" @extra
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$refs = @('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.CoreModule.dll') |
    ForEach-Object { "/reference:$managed\$_" }
$runner = Join-Path $root 'offline-check\VerifyBetweenspaceMaps.exe'
& "$unity\NetCoreRuntime\dotnet.exe" "$unity\DotNetSdkRoslyn\csc.dll" /noconfig /nostdlib+ /nowarn:0649 /target:exe `
    "/out:$runner" @refs "/reference:$root\offline-check\Assembly-CSharp.dll" `
    "/reference:$unity\MonoBleedingEdge\lib\mono\4.5\System.Web.Extensions.dll" (Join-Path $PSScriptRoot 'verify_betweenspace_maps.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$previous = $env:MONO_PATH
try {
    $env:MONO_PATH = "$managed;$root\offline-check;$unity\MonoBleedingEdge\lib\mono\4.5"
    & "$unity\MonoBleedingEdge\bin\mono.exe" $runner $project
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally { $env:MONO_PATH = $previous }
