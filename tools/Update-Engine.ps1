#requires -Version 7.0
[CmdletBinding()]
param(
    [switch] $Pinned,
    [string] $GodotSharp = $env:GODOT_SHARP,
    [string] $Python = $env:DEEPBLUE_PYTHON,
    [ValidateRange(1,64)][int] $Jobs = 10
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$engine = Join-Path $root 'engine'

if (!$GodotSharp) {
    $documents = [Environment]::GetFolderPath('MyDocuments')
    $GodotSharp = Join-Path $documents 'Godot_v4.7.2-stable_mono_win64/GodotSharp'
}
if (!(Test-Path -LiteralPath "$GodotSharp/Api/Debug/GodotSharp.dll")) {
    throw 'Pass -GodotSharp or set GODOT_SHARP to the Godot 4.7.2 .NET GodotSharp directory.'
}
if (!$Python) {
    $Python = "$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
    if (!(Test-Path -LiteralPath $Python)) { $Python = 'python' }
}
$Python = (Get-Command -Name $Python -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source

if (Test-Path -LiteralPath "$engine/.git") {
    $edits = git -C $engine status --porcelain --untracked-files=normal
    if ($LASTEXITCODE -or $edits) {
        throw 'Check local engine changes first. Develop in the separate DeepBlueEngine checkout.'
    }
}

# Use the gitlink from the index for reproducible builds, or fetch the branch
# configured in .gitmodules. Never force a checkout or stage a new pin here.
$options = @('submodule', 'update', '--init', '--checkout')
if (!$Pinned) { $options += '--remote' }
git -C $root @options -- engine
if ($LASTEXITCODE -or !(Test-Path -LiteralPath "$engine/.git")) {
    throw 'Engine checkout failed. Check GitHub access to the private DeepBlueEngine repository.'
}
$revision = git -C $engine rev-parse HEAD
if ($LASTEXITCODE) { throw 'Cannot resolve engine revision.' }
Write-Host "Building Deep Blue Engine $revision"
& "$engine/Build-AfterRain.ps1" -GodotSharp $GodotSharp -Python $Python -Jobs $Jobs
& "$engine/Test-Engine.ps1"
Write-Host "Deep Blue Engine ready: $revision"
