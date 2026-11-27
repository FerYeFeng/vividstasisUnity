param([string[]]$Tests = @('results','worldcross','worldcross_requests','worldcross_interop','worldcross_presentation','hold_sounds','press_effects','effect_pool','note_rendering','evan','evan_shaders','plaudite','supernova','plaudite_pixels','gameplay_story','song_search','osu_skins','osu_skin_layout','ui_text','soundscan','song_timeline','tilt_projection'), [switch]$SkipScenes)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$auditPath = 'E:/Documents/Codex/2026-10-12/ban/work'
$checkPath = Join-Path $auditPath 'offline-check'
$managedPath = Join-Path $auditPath 'UnityAudit/Build/VividStasisUnity_Data/Managed'
$unityData = 'D:/Program Files/Unity/6000.0.71f1/Editor/Data'
$dotnetPath = Join-Path $unityData 'NetCoreRuntime/dotnet.exe'
$compilerPath = Join-Path $unityData 'DotNetSdkRoslyn/csc.dll'
$monoPath = Join-Path $unityData 'MonoBleedingEdge/bin/mono.exe'
$monoLibraries = Join-Path $unityData 'MonoBleedingEdge/lib/mono/4.5'
$pythonPath = 'C:/Users/20492/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
foreach ($response in @('compile.rsp','worldcross-editor.rsp')) {
    $responsePath = Join-Path $checkPath $response
    $existing = Get-Content -LiteralPath $responsePath
    $sourceFolder = if ($response -eq 'compile.rsp') { 'Assets/Scripts' } else { 'Assets/Editor' }
    $extra = Get-ChildItem -LiteralPath (Join-Path $projectPath $sourceFolder) -Filter '*.cs' |
        Where-Object { $existing -notcontains ('"' + $_.FullName + '"') -and
            $existing -notcontains ('"' + $_.FullName.Replace('\','/') + '"') } |
        ForEach-Object { $_.FullName }
    & $dotnetPath $compilerPath /noconfig /nowarn:0649,0169 "@$responsePath" @extra
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$previousMonoPath = $env:MONO_PATH
try {
    $env:MONO_PATH = "$managedPath;$checkPath;$monoLibraries"
    foreach ($test in $Tests) {
        $testPath = Join-Path $checkPath ("Verify_" + $test + ".exe")
        & $dotnetPath $compilerPath /noconfig /nostdlib+ /target:exe "/out:$testPath" `
            "/reference:$managedPath/mscorlib.dll" "/reference:$managedPath/netstandard.dll" `
            "/reference:$managedPath/System.dll" "/reference:$managedPath/System.Core.dll" `
            "/reference:$managedPath/System.IO.Compression.dll" "/reference:$managedPath/System.IO.Compression.FileSystem.dll" `
            "/reference:$managedPath/UnityEngine.CoreModule.dll" "/reference:$managedPath/UnityEngine.UI.dll" `
            "/reference:$checkPath/Assembly-CSharp.dll" `
            "/reference:$monoLibraries/System.Web.Extensions.dll" (Join-Path $PSScriptRoot ("verify_" + $test + ".cs"))
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        if ($test -eq 'results' -or $test -eq 'evan') {
            & $monoPath $testPath $projectPath (Join-Path $auditPath 'gml-all/CodeEntries')
        }
        elseif ($test -eq 'soundscan' -or $test -eq 'song_search' -or $test -eq 'plaudite' -or $test -eq 'supernova' -or $test -eq 'osu_skins' -or $test -eq 'note_rendering' -or $test -eq 'gameplay_story') {
            & $monoPath $testPath $projectPath
        }
        elseif ($test -eq 'worldcross_interop') {
            # Unity's bundled standalone Mono is x86; callback layouts require
            # the host's x64 .NET runtime, without loading or initializing Steam.
            & $testPath
        }
        elseif ($test -eq 'evan_shaders' -or $test -eq 'plaudite_pixels') { & $testPath $projectPath }
        elseif ($test -eq 'press_effects') {
            & $monoPath $testPath (Join-Path $projectPath 'Assets/StreamingAssets/Effects/scripts.json')
        }
        else { & $monoPath $testPath }
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    foreach ($test in $(if ($SkipScenes) { @() } else { @('results_scenes','worldcross_scenes','worldcross_exports','empty_ui_text','song_search_scenes') })) {
        & $pythonPath (Join-Path $PSScriptRoot ("verify_" + $test + ".py"))
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
}
finally { $env:MONO_PATH = $previousMonoPath }
