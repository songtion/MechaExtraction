[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Output,
    [string] $Editor=(Join-Path $PSScriptRoot 'godot/bin/godot.windows.editor.x86_64.mono.console.exe')
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$project=Join-Path $Output 'export-test'
if(Test-Path -LiteralPath $project){ throw "Use a new output directory for $project" }
$null=New-Item -ItemType Directory -Path "$project/scripts/afterrain/fx" -Force
Copy-Item -LiteralPath "$root/addons" -Destination "$project/addons" -Recurse
Copy-Item -LiteralPath "$root/scripts/afterrain/fx/glass_break.gd" -Destination "$project/scripts/afterrain/fx"
Copy-Item -LiteralPath "$root/export_presets.cfg" -Destination $project
$settings=Get-Content -LiteralPath "$root/project.godot" -Raw
$plugins=[regex]::Match($settings,'(?ms)^\[editor_plugins\].*?(?=^\[|\z)').Value
Set-Content -LiteralPath "$project/project.godot" -Encoding utf8 -Value @(
    'config_version=5','[application]','config/name="DeepBlueBakeCheck"',$plugins
)
$oldData=$env:APPDATA
try {
    $env:APPDATA=(New-Item -ItemType Directory -Path "$Output/profile").FullName
    $zip=Join-Path $Output 'probe.zip'
    # There is deliberately no developer cache anywhere in this project.
    # Export starts the filesystem scan itself. Exercise the cold path
    # without starting and stopping a separate editor to warm its cache.
    & $Editor --headless --path $project --export-pack 'Windows Desktop' $zip *> "$Output/pack.log"
    if($LASTEXITCODE -or !(Select-String -LiteralPath "$Output/pack.log" -SimpleMatch 'AFTER_RAIN_BAKED')) {
        Get-Content "$Output/pack.log" -Tail 15
        throw 'No destruction bake during export'
    }
    $archive=[IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $file=$archive.GetEntry('scripts/afterrain/collapse.bin')
        if(!$file){ throw 'Missing collapse.bin in export' }
        $digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($file.Open()))
        $reference=(Get-FileHash -LiteralPath "$root/scripts/afterrain/collapse.bin").Hash
        if($digest -ne $reference){throw 'Export and checked-in editor bake disagree'}
        Write-Output "BAKE_EXPORT_OK bytes=$($file.Length) sha256=$digest"
    } finally { $archive.Dispose() }
} finally { $env:APPDATA=$oldData }
