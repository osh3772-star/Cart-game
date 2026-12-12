# Rebuilds course03 from its source:
#   centreline (layout.py) -> height field (terrain.py) -> Blender meshes, .blend and review renders (build.py)
#   -> Unity: course assets, course03 test scene, race scene, menu (KartCoreSetup.BuildAll)
#   -> optional play-mode acceptance (-Acceptance) and Windows build (-Player).
# Edit the layout in layout.py, close this project in the Unity Editor, then run this script.
# Intermediate files go to %TEMP%\course03_build; the .blend and renders go to Builds\course03-art.
# Blender and Unity paths can be overridden with the BLENDER and UNITY environment variables.
param([switch]$NoRender, [switch]$Acceptance, [switch]$Player)
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$project = (Resolve-Path (Join-Path $src '..\..')).Path
$blender = if ($env:BLENDER) { $env:BLENDER } else { 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' }
$unity = if ($env:UNITY) { $env:UNITY } else { 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe' }
$work = Join-Path ([IO.Path]::GetTempPath()) 'course03_build'
New-Item -ItemType Directory -Force $work | Out-Null

function Invoke-Unity([string]$method, [string]$log, [switch]$NoQuit) {
    $argList = @('-batchmode') + $(if ($NoQuit) { @() } else { @('-quit') }) + @('-projectPath', "`"$project`"", '-executeMethod', $method, '-logFile', "`"$log`"")
    $p = Start-Process -FilePath $unity -ArgumentList $argList -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "$method failed (exit $($p.ExitCode)); see $log" }
}

function Invoke-Native([string]$file, [string[]]$argList, [string]$log) {
    # Start-Process keeps stderr (Blender and Python warnings) out of PowerShell's error stream.
    $p = Start-Process -FilePath $file -ArgumentList $argList -Wait -PassThru -NoNewWindow -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    if ($p.ExitCode -ne 0) { throw "$file $($argList -join ' ') failed (exit $($p.ExitCode)); see $log" }
}

Write-Host '== centreline and height field'
Invoke-Native 'python' @("`"$src\layout.py`"") "$work\layout.log"
Invoke-Native 'python' @("`"$src\terrain.py`"") "$work\terrain.log"
Get-Content "$work\terrain.log"

Write-Host '== Blender meshes, course03.blend and renders'
$extra = if ($NoRender) { @('--', 'norender') } else { @() }
Invoke-Native $blender (@('-b', '--factory-startup', '--python-exit-code', '1', '-P', "`"$src\build.py`"") + $extra) "$work\blender.log"

Write-Host '== Unity scenes'
Invoke-Unity 'KartCoreSetup.BuildAll' "$work\unity-setup.log"

if ($Acceptance) {
    Write-Host '== play-mode acceptance'
    $test = Join-Path $project 'Assets\Editor\Course03Acceptance.cs'
    Copy-Item "$src\unity\Course03Acceptance.cs" $test
    try { Invoke-Unity 'Course03Acceptance.Run' "$work\playtest.log" -NoQuit }
    finally { Remove-Item -Force $test, "$test.meta" -ErrorAction SilentlyContinue }
    Get-Content "$work\acceptance.json"
}
if ($Player) {
    Write-Host '== Windows build'
    Invoke-Unity 'GameBuild.Build' "$work\player.log"
}
Write-Host "course03 rebuilt. Logs: $work"
