param([switch]$EpisodeOne)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$auditPath = 'E:\Documents\Codex\2026-10-12\ban\work'
$checkPath = Join-Path $auditPath 'offline-check'
$managedPath = Join-Path $auditPath 'UnityAudit\Build\VividStasisUnity_Data\Managed'
$unityData = 'D:\Program Files\Unity\6000.0.71f1\Editor\Data'
$dotnetPath = Join-Path $unityData 'NetCoreRuntime\dotnet.exe'
$compilerPath = Join-Path $unityData 'DotNetSdkRoslyn\csc.dll'
$monoPath = Join-Path $unityData 'MonoBleedingEdge\bin\mono.exe'
$monoLibraries = Join-Path $unityData 'MonoBleedingEdge\lib\mono\4.5'
$pythonPath = 'C:\Users\20492\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'
& $pythonPath (Join-Path $PSScriptRoot 'verify_story_compiler.py')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $pythonPath (Join-Path $PSScriptRoot 'import_story_source.py')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $pythonPath (Join-Path $PSScriptRoot 'extract_story_localization.py')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$responsePath = Join-Path $checkPath 'compile.rsp'
$existing = Get-Content -LiteralPath $responsePath
$extra = Get-ChildItem -LiteralPath (Join-Path $projectPath 'Assets\Scripts') -Filter '*.cs' |
    Where-Object { $existing -notcontains ('"' + $_.FullName + '"') } |
    ForEach-Object { $_.FullName }
& $dotnetPath $compilerPath /noconfig /nowarn:0649,0169 "@$responsePath" @extra
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$previousMonoPath = $env:MONO_PATH
try {
    $env:MONO_PATH = "$managedPath;$checkPath;$monoLibraries"
    foreach ($test in @('Text', 'Library', 'Rooms')) {
        $testPath = Join-Path $checkPath "VerifyStory$test.exe"
        $sourcePath = Join-Path $PSScriptRoot $(if ($test -eq 'Rooms') { 'verify_room_session.cs' } else {
            'verify_story_' + $test.ToLowerInvariant() + '.cs' })
        $arguments = @('/noconfig', '/nostdlib+', '/target:exe', "/out:$testPath",
            "/reference:$managedPath\mscorlib.dll", "/reference:$managedPath\netstandard.dll", "/reference:$managedPath\System.dll",
            "/reference:$managedPath\System.Core.dll", "/reference:$checkPath\Assembly-CSharp.dll",
            "/reference:$monoLibraries\System.Web.Extensions.dll", "/reference:$managedPath\UnityEngine.CoreModule.dll", $sourcePath)
        if ($test -eq 'Rooms') { $arguments += Join-Path $projectPath 'Assets/Editor/ContentVideoFixture.cs' }
        & $dotnetPath $compilerPath @arguments
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        if ($test -eq 'Text') {
            & $monoPath $testPath (Join-Path $projectPath 'Verification\story-text-tests.json')
        }
        elseif ($test -eq 'Rooms') {
            & $monoPath $testPath $projectPath
        }
        elseif ($EpisodeOne) {
            & $monoPath $testPath (Join-Path $projectPath 'Assets\StreamingAssets\Story\scripts.json') --episode-one
        }
        else {
            & $monoPath $testPath (Join-Path $projectPath 'Assets\StreamingAssets\Story\scripts.json')
        }
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
}
finally { $env:MONO_PATH = $previousMonoPath }
