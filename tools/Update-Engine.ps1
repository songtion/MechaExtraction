#requires -Version 7.0
# Game-side installer. Only fetch the binary distribution, never the source repository.
[CmdletBinding(DefaultParameterSetName='Latest')]
param(
    [Parameter(ParameterSetName='Pinned')][switch] $Pinned,
    [Parameter(ParameterSetName='Check')][switch] $Check,
    [Parameter(ParameterSetName='Editor')][switch] $Editor
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$remote = 'https://github.com/kyu9996/DeepBlueEngineRuntime.git'
$lock = Join-Path $root 'DeepBlueEngine.lock.json'
$cache = Join-Path $root '.deepblue'
$exe = 'godot.windows.editor.x86_64.mono.console.exe'
if (!(Test-Path -LiteralPath "$root/project.godot")) { throw 'Run this script from a Godot project tools directory.' }
if (Test-Path -LiteralPath "$root/engine/.git") { throw 'Migrate the old engine submodule before installing a runtime.' }

function Test-Distribution([string] $Folder, $Pin) {
    $manifest = Join-Path $Folder 'manifest.json'
    if ((Get-FileHash -LiteralPath $manifest).Hash -ne $Pin.manifestSha256) { throw 'Manifest mismatch.' }
    $data = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json -AsHashtable
    if ($data.source -ne $Pin.source -or $data.platform -ne 'windows-x86_64-mono') { throw 'Unexpected build.' }
    $bin = Join-Path $Folder 'bin'
    $files = @(Get-ChildItem -LiteralPath $bin -File -Recurse -Force)
    if ($files.Count -ne $data.files.Count -or !$data.files.Contains($exe)) { throw 'Incomplete engine package.' }
    foreach ($file in $files) {
        $path = [IO.Path]::GetRelativePath($bin,$file.FullName).Replace('\','/')
        if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne $data.files[$path]) { throw "Engine file mismatch: $path" }
    }
    $version = & "$bin/$exe" --headless --version
    if ($LASTEXITCODE -or !$version) { throw 'Editor version check failed.' }
    Write-Host "Deep Blue $($Pin.source) / $version"
}

if ($Pinned -or $Check -or $Editor) {
    $pin = Get-Content -LiteralPath $lock -Raw | ConvertFrom-Json
    if ($pin.runtime -cnotmatch '^[a-f0-9]{40}$' -or $pin.source -cnotmatch '^[a-f0-9]{40}$' -or
        $pin.manifestSha256 -notmatch '^[a-f0-9]{64}$') { throw 'Invalid DeepBlueEngine.lock.json.' }
    $target = Join-Path $cache $pin.runtime
    if ($Check -or $Editor -or (Test-Path -LiteralPath $target)) {
        Test-Distribution $target $pin
        if ($Editor) { & "$target/bin/$exe" --editor --path $root }
        return
    }
}

New-Item -ItemType Directory -Path $cache -Force | Out-Null
$stage = Join-Path $cache ([guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    $ref = if ($Pinned) { $pin.runtime } else { 'refs/heads/main' }
    # No permanent Git remote, working copy or push credentials in the game.
    git init -q "$stage/download"
    if ($LASTEXITCODE) { throw 'Cannot initialize temporary download.' }
    git -C "$stage/download" fetch -q --no-tags --depth=1 $remote $ref
    if ($LASTEXITCODE) { throw 'Cannot fetch DeepBlueEngineRuntime. Check GitHub read access.' }
    $revision = git -C "$stage/download" rev-parse FETCH_HEAD
    if ($LASTEXITCODE -or $revision -cnotmatch '^[a-f0-9]{40}$') { throw 'Invalid runtime revision.' }
    git -C "$stage/download" checkout -q FETCH_HEAD -- manifest.json 'runtime.zip*'
    if ($LASTEXITCODE) { throw 'Missing runtime package.' }
    # The first release was a single zip. Newer releases split the same byte
    # stream across several Git blobs, verified as one archive before extraction.
    $archive = "$stage/download/runtime.zip"
    if (!(Test-Path -LiteralPath $archive)) {
        $output = [IO.File]::Create($archive)
        try {
            foreach ($part in Get-ChildItem -LiteralPath "$stage/download" -File | Where-Object Name -Match '^runtime\.zip\.\d{4}$' | Sort-Object Name) {
                $inputStream = $part.OpenRead()
                try { $inputStream.CopyTo($output) } finally { $inputStream.Dispose() }
            }
        } finally { $output.Dispose() }
    }
    $manifest = "$stage/download/manifest.json"
    $data = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json -AsHashtable
    if ($data.source -cnotmatch '^[a-f0-9]{40}$') { throw 'Invalid engine revision.' }
    if (!$Pinned) {
        $pin = [ordered]@{runtime=$revision; source=$data.source; manifestSha256=(Get-FileHash -LiteralPath $manifest).Hash}
    }
    if ($pin.runtime -ne $revision -or (Get-FileHash -LiteralPath $manifest).Hash -ne $pin.manifestSha256 -or
        (Get-FileHash -LiteralPath $archive).Hash -ne $data.archiveSha256) {
        throw 'Runtime download verification failed.'
    }
    $target = Join-Path $cache $revision
    if (!(Test-Path -LiteralPath $target)) {
        [IO.Compression.ZipFile]::ExtractToDirectory($archive,"$stage/package/bin")
        Copy-Item -LiteralPath $manifest -Destination "$stage/package"
        Test-Distribution "$stage/package" $pin
        Get-ChildItem -LiteralPath "$stage/package" -Recurse -File | ForEach-Object { $_.IsReadOnly = $true }
        # Windows can briefly retain a handle after the editor version probe.
        for ($attempt = 0; ; $attempt++) {
            try {
                [IO.Directory]::Move("$stage/package",$target)
                break
            } catch [System.IO.IOException], [System.UnauthorizedAccessException] {
                if ($attempt -ge 12 -or (Test-Path -LiteralPath $target)) { throw }
                Start-Sleep -Milliseconds 250
            }
        }
    } else {
        Test-Distribution $target $pin
    }
    if (!$Pinned) {
        $pin | ConvertTo-Json | Set-Content -LiteralPath "$stage/pin.json" -Encoding utf8
        [IO.File]::Move("$stage/pin.json",$lock,$true)
    }
    Write-Host "Installed $target/bin/$exe"
} finally {
    if ([IO.Path]::GetDirectoryName($stage) -eq $cache -and [IO.Path]::GetFileName($stage) -match '^[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
