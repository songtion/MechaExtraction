[CmdletBinding()]
param(
    [string] $Editor = (Join-Path $PSScriptRoot 'godot/bin/godot.windows.editor.x86_64.mono.console.exe'),
    [string] $Output = (Join-Path $PSScriptRoot ('.build/test-' + [Guid]::NewGuid().ToString('N').Substring(0,8))),
    [switch] $Stock,
    [switch] $CompareFeatures,
    [switch] $Study,
    [switch] $Motion,
    [switch] $Wild,
    [switch] $PropsOnly,
    [switch] $WeatherOnly
)
$ErrorActionPreference = 'Stop'
$Editor = (Resolve-Path -LiteralPath $Editor).Path
$root = Split-Path -Parent $PSScriptRoot
if (Test-Path -LiteralPath $Output) { throw 'Choose a new output directory for the test.' }
$Output = (New-Item -ItemType Directory -Path $Output -Force).FullName
$project = (New-Item -ItemType Directory -Path (Join-Path $Output 'project')).FullName

function Set-AfterRainFixture([string] $File, [string] $Before, [string] $After) {
    $path = Join-Path $project $File
    $text = Get-Content -LiteralPath $path -Raw
    if (!$text.Contains($Before)) { throw "Unexpected fixture source in $File." }
    Set-Content -LiteralPath $path -Value $text.Replace($Before,$After) -NoNewline -Encoding utf8
}

function Invoke-AfterRainTest([string] $Name, [string[]] $Options, [string] $Required) {
    $log = Join-Path $Output "$Name-output.log"
    & $Editor --path $project --log-file "$Output/$Name.log" @Options *> $log
    $exit = $LASTEXITCODE
    $text = Get-Content -LiteralPath $log -Raw
    $needsFx = $Name -in 'native','stock'
    if ($exit -or $text -match 'ERROR:|SHADER ERROR|SCRIPT ERROR' -or ($Required -and $text -notmatch $Required) -or
        ($needsFx -and ($text -notmatch 'FX_PEAK' -or $text -notmatch 'MATERIAL_GLOW_OK'))) {
        Get-Content -LiteralPath $log -Tail 35
        throw "Failed $Name. See $log"
    }
    Select-String -LiteralPath $log -Pattern '^TEST |^CAPTURE |^AFTER_RAIN_NATIVE|^RENDER_SMOKE|^TRAVEL_CPU_US |^DEVICE |^SLOWEST ' | ForEach-Object Line
}

foreach ($item in 'Main.tscn','MechaExtraction.csproj','MechaExtraction.sln','project.godot','scripts') {
    Copy-Item -LiteralPath (Join-Path $root $item) -Destination $project -Recurse
}
Copy-Item -LiteralPath "$PSScriptRoot/tests/raid_bench.gd" -Destination "$project/bench.gd"
Copy-Item -LiteralPath "$PSScriptRoot/tests/native.gd" -Destination $project
Set-AfterRainFixture 'scripts/Net.cs' '(int)(GD.Randi() % 100000)' '1215'
Set-AfterRainFixture 'scripts/Player.cs' 'Input.MouseMode = Input.MouseModeEnum.Captured;' 'Input.MouseMode = Input.MouseModeEnum.Visible;'
Set-AfterRainFixture 'project.godot' 'config/name="MechaExtraction"' 'config/name="MechaExtraction_Rain_QA"'
Set-AfterRainFixture 'Main.tscn' 'load_steps=2' 'load_steps=3'
Set-AfterRainFixture 'Main.tscn' '[node name="Main"' ('[ext_resource type="Script" path="res://bench.gd" id="2"]' + [Environment]::NewLine + '[node name="Main"')
Add-Content -LiteralPath "$project/Main.tscn" -Value @'

[node name="Benchmark" type="Node" parent="."]
script = ExtResource("2")
'@

$oldData = $env:APPDATA
Push-Location -LiteralPath $project
try {
    Write-Output "Test files in $Output"
    dotnet build MechaExtraction.csproj -p:NuGetAudit=false *> "$Output/build.log"
    if ($LASTEXITCODE) { throw "See $Output/build.log" }
    $env:APPDATA = (New-Item -ItemType Directory -Path "$Output/appdata").FullName
    Invoke-AfterRainTest 'import' @('--headless','--import') ''
    if (!$Stock) {
        Invoke-AfterRainTest 'native-tests' @('--headless','--script','res://native.gd') 'AFTER_RAIN_NATIVE failures=0'
    }
    $run = @('--no-focus','--resolution','1920x1080','--disable-vsync','--rendering-method','forward_plus',
             '--rendering-driver','vulkan','--quit-after','2000','--','--map=0','--autoraid','--bot=0:god;160:quit')
    if ($PropsOnly) {
        Invoke-AfterRainTest 'study' ($run + @('--rain-study','--rain-props')) 'STUDY_COMPLETE'
        return
    }
    if ($Motion -or $Wild) {
        $record = @('--no-focus','--resolution','1280x720','--disable-vsync','--audio-driver','Dummy',
                    '--rendering-method','forward_plus','--rendering-driver','vulkan','--quit-after','1800','--fixed-fps','30','--','--autoraid')
    }
    if ($Wild) {
        New-Item -ItemType Directory -Path "$Output/wild" | Out-Null
        foreach ($level in 0,2) {
            $last = if ($level -eq 0) { 360 } else { 450 }
            Invoke-AfterRainTest "wild$level" ($record + @("--map=$level",'--bot=0:god;160:quit','--rain-wild')) "(?s)WILD_DONE $last.*LIGHT_TEST"
        }
        if ((Get-ChildItem -LiteralPath "$Output/wild" -Filter '*.jpg').Count -ne 450) { throw 'Missing wild frames' }
        if ($Stock) { Invoke-AfterRainTest 'stock' $run 'TEST stock ' }
        else { Invoke-AfterRainTest 'native' $run 'RENDER_SMOKE_OK' }
        if (!$Motion -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
    }
    if ($Motion) {
        New-Item -ItemType Directory -Path "$Output/motion" | Out-Null
        $path = '--bot=0:god;5.84:k+W;7.08:k-W;7.35:b+R;8.51:b-R;8.8:k+A;9.9:k-A;10:k+W;11:k-W;160:quit'
        $chase = $record + @('--map=0',$path,'--rain-camera')
        Invoke-AfterRainTest 'camera30' $chase 'CAMERA_CHECK 30'
        Invoke-AfterRainTest 'camera120' (($chase -replace '^30$', '120') + '--high-rate') 'CAMERA_CHECK 120'
        foreach ($level in 0,2) {
            $last = if ($level -eq 0) { 360 } else { 450 }
            Invoke-AfterRainTest "motion$level" ($record + @("--map=$level",'--bot=0:god;160:quit','--rain-motion')) "REEL_END $last"
        }
        if ((Get-ChildItem -LiteralPath "$Output/motion" -Filter '*.jpg').Count -ne 720) { throw 'Missing recording frames' }
        if (Get-Command ffmpeg -ErrorAction SilentlyContinue) {
            & ffmpeg -nostdin -loglevel error -framerate 30 -i "$Output/motion/%04d.jpg" -frames:v 720 -an -c:v libx264 -threads 3 -crf 16 -preset fast -pix_fmt yuv420p -movflags +faststart "$Output/afterrain.mp4"
            if ($LASTEXITCODE) { throw 'Could not encode afterrain.mp4' }
        }
    }
    if ($WeatherOnly -or $Study) {
        if ($Study) {
            $plant = $run -replace '^--map=0$', '--map=2'
            Invoke-AfterRainTest 'foundry' $plant 'FOUNDRY_OK'
        }
        Invoke-AfterRainTest 'weather' ($run + '--rain-weather-study') 'WEATHER_STUDY_OK'
        if ($WeatherOnly) { return }
    }
    Invoke-AfterRainTest 'legacy' ($run + '--rain-legacy') 'TEST legacy '
    if ($Stock) {
        Invoke-AfterRainTest 'stock' $run 'TEST stock '
    } else {
        Invoke-AfterRainTest 'native' $run 'RENDER_SMOKE_OK'
        Invoke-AfterRainTest 'fallback' ($run + @('--no-rain-geometry','--no-rain-gi')) 'TEST native_static_nofield '
        if ($CompareFeatures) {
            Invoke-AfterRainTest 'gi' ($run + '--no-rain-geometry') 'TEST native_static '
            Invoke-AfterRainTest 'geometry' ($run + '--no-rain-gi') 'TEST native_nofield '
        }
    }
    if ($Study) {
        Invoke-AfterRainTest 'study' ($run + '--rain-study') 'STUDY_COMPLETE'
    }
} finally {
    Pop-Location
    $env:APPDATA = $oldData
}
