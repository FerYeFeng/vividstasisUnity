$ErrorActionPreference = 'Stop'
$auditPath = 'E:/Documents/Codex/2026-10-12/ban/work/offline-check'
$managedPath = 'E:/Documents/Codex/2026-10-12/ban/work/UnityAudit/Build/VividStasisUnity_Data/Managed'
$unityPath = 'D:/Program Files/Unity/6000.0.71f1/Editor/Data'
& "$unityPath/NetCoreRuntime/dotnet.exe" "$unityPath/DotNetSdkRoslyn/csc.dll" /noconfig /nostdlib+ /target:exe `
    "/out:$auditPath/ExportBindingSchema.exe" "/reference:$managedPath/mscorlib.dll" `
    "/reference:$managedPath/netstandard.dll" "/reference:$managedPath/System.dll" `
    "/reference:$managedPath/System.Core.dll" "/reference:$managedPath/UnityEngine.CoreModule.dll" `
    "/reference:$managedPath/UnityEngine.AudioModule.dll" "/reference:$managedPath/UnityEngine.TextRenderingModule.dll" `
    "/reference:$managedPath/UnityEngine.UIModule.dll" "/reference:$managedPath/UnityEngine.UI.dll" `
    "/reference:$auditPath/Assembly-CSharp.dll" `
    "/reference:$unityPath/MonoBleedingEdge/lib/mono/4.5/System.Web.Extensions.dll" `
    (Join-Path $PSScriptRoot 'export_binding_schema.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$previousMonoPath = $env:MONO_PATH
try {
    $env:MONO_PATH = "$managedPath;$auditPath;$unityPath/MonoBleedingEdge/lib/mono/4.5"
    & "$unityPath/MonoBleedingEdge/bin/mono.exe" "$auditPath/ExportBindingSchema.exe" `
        (Join-Path (Split-Path -Parent $PSScriptRoot) 'Verification/binding-types.json')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally { $env:MONO_PATH = $previousMonoPath }
& 'C:/Users/20492/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe' `
    (Join-Path $PSScriptRoot 'verify_scene_binding_types.py')
