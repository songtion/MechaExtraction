# Windows editor build. Use a private console checkout and its own build
# flags for platform targets. The portable module lives in modules/afterrain.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $GodotSharp,
    [string] $Python = 'python',
    [ValidateRange(1,64)][int] $Jobs = 10
)

$ErrorActionPreference = 'Stop'
$revision = 'ed1daf0bf001b61586d9930840f2f1394092c079'
$checkout = Join-Path $PSScriptRoot 'godot'
$build = Join-Path $PSScriptRoot '.build'
$source = Join-Path $PSScriptRoot 'modules/afterrain'
$destination = Join-Path $checkout 'modules/afterrain'
$GodotSharp = (Resolve-Path -LiteralPath $GodotSharp).Path
$api = Join-Path $GodotSharp 'Api/Debug/GodotSharp.dll'
if (!(Test-Path -LiteralPath $api) -or (Get-Item -LiteralPath $api).VersionInfo.FileVersion -ne '4.7.2.0') {
    throw 'Pass the GodotSharp directory from the 4.7.2-stable .NET Windows editor.'
}
if (!(Test-Path -LiteralPath $checkout)) {
    git clone --depth=1 --single-branch --branch 4.7.2-stable --origin upstream https://github.com/godotengine/godot.git $checkout
    if ($LASTEXITCODE) { throw 'Godot clone failed.' }
    git -C $checkout switch -c codex/afterrain-4.7.2
    if ($LASTEXITCODE) { throw 'Branch creation failed.' }
}
$base = git -C $checkout rev-parse HEAD
if ($base -ne $revision) { throw "Expected $revision in $checkout. Found $base." }
# Apply once to the pinned checkout. Abort if local edits overlap the patch.
foreach ($name in 'reflection-cubemap-lifetime.patch','deepblue-splash.patch','worker-pool-shutdown.patch') {
    $patch = Join-Path $PSScriptRoot "patches/$name"
    git -C $checkout apply --reverse --check --quiet $patch
    if ($LASTEXITCODE) {
        git -C $checkout apply $patch
        if ($LASTEXITCODE) { throw "Could not apply $patch in $checkout." }
    }
}
New-Item -ItemType Directory -Path $build,$destination -Force | Out-Null
$site = Join-Path $build 'site'
$oldPythonPath = $env:PYTHONPATH
$oldVSLang = $env:VSLANG
$oldEncoding = $env:PYTHONUTF8
Push-Location -LiteralPath $checkout
try {
    $env:PYTHONPATH = $site
    $env:PYTHONUTF8 = '1'
    $env:VSLANG = '1033'
    if (!(Test-Path -LiteralPath "$site/SCons")) {
        & $Python -m pip install --target $site 'SCons==4.9.1'
        if ($LASTEXITCODE) { throw 'SCons installation failed.' }
    }
    # The nested clone is an ignored build tree. Keep any different local
    # versions in .build before replacing them with the tracked module.
    $backup = Join-Path $build ('previous-' + [Guid]::NewGuid().ToString('N'))
    foreach ($file in Get-ChildItem -LiteralPath $source -File) {
        $target = Join-Path $destination $file.Name
        if (Test-Path -LiteralPath $target) {
            if ((Get-FileHash -LiteralPath $target).Hash -eq (Get-FileHash -LiteralPath $file.FullName).Hash) { continue }
            New-Item -ItemType Directory -Path $backup -Force | Out-Null
            Copy-Item -LiteralPath $target -Destination $backup
        }
        Copy-Item -LiteralPath $file.FullName -Destination $target -Force
    }
    & $Python -m SCons platform=windows target=editor arch=x86_64 module_mono_enabled=yes d3d12=no accesskit=no scu_build=yes scu_limit=12 optimize=size debug_symbols=no lto=none "-j$Jobs"
    if ($LASTEXITCODE) { throw 'Godot build failed.' }
    Copy-Item -LiteralPath $GodotSharp -Destination (Join-Path $checkout 'bin') -Recurse -Force
    Get-ChildItem -LiteralPath (Join-Path $checkout 'bin') -File -Filter 'godot*.exe' | Select-Object -ExpandProperty FullName
} finally {
    Pop-Location
    $env:PYTHONPATH = $oldPythonPath
    $env:VSLANG = $oldVSLang
    $env:PYTHONUTF8 = $oldEncoding
}
