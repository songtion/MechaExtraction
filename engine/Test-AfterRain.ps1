[CmdletBinding()]
param(
    [string] $Editor = (Join-Path $PSScriptRoot 'godot/bin/godot.windows.editor.x86_64.mono.console.exe'),
    [string] $Output = (Join-Path $PSScriptRoot ('.build/test-' + [Guid]::NewGuid().ToString('N').Substring(0,8))),
    [switch] $Stock,
    [switch] $CompareFeatures,
    [switch] $Study,
    [switch] $Lighting,
    [switch] $Detail,
    [switch] $Regions,
    [switch] $Motion,
    [switch] $Velocity,
    [switch] $Optics,
    [switch] $Flow,
    [switch] $Damage,
    [switch] $Buildings,
    [switch] $Bearing,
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
    $missingRelease = $Name -match '^(region|member)\d+$' -and $text -notmatch 'CAPTURE_RELEASED'
    if ($exit -or $missingRelease -or $text -match 'ERROR:|SHADER ERROR|SCRIPT ERROR' -or ($Required -and $text -notmatch $Required) -or
        ($needsFx -and ($text -notmatch 'FX_PEAK' -or $text -notmatch 'MATERIAL_GLOW_OK'))) {
        Get-Content -LiteralPath $log -Tail 35
        throw "Failed $Name. See $log"
    }
    Select-String -LiteralPath $log -Pattern '^TEST |^REGION_OK |^CAPTURE |^AFTER_RAIN_NATIVE|^RENDER_SMOKE|^TRAVEL_CPU_US |^DEVICE |^SLOWEST ' | ForEach-Object Line
}

foreach ($item in 'Main.tscn','MechaExtraction.csproj','MechaExtraction.sln','project.godot','scripts','addons') {
    Copy-Item -LiteralPath (Join-Path $root $item) -Destination $project -Recurse
}
Copy-Item -LiteralPath "$PSScriptRoot/tests/raid_bench.gd" -Destination "$project/bench.gd"
Copy-Item -LiteralPath "$PSScriptRoot/tests/bearing_study.gd" -Destination "$project/bearing_study.gd"
Copy-Item -LiteralPath "$PSScriptRoot/tests/native.gd" -Destination $project
Copy-Item -LiteralPath "$PSScriptRoot/tests/rubble.gd" -Destination $project
Copy-Item -LiteralPath "$PSScriptRoot/tests/rubble_measure.gd" -Destination $project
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
        Invoke-AfterRainTest 'bake' @('--headless','--script','res://addons/afterrain_bake/bake.gd') 'AFTER_RAIN_BAKED'
        Invoke-AfterRainTest 'native-tests' @('--headless','--script','res://native.gd') 'AFTER_RAIN_NATIVE failures=0'
        Invoke-AfterRainTest 'rubble' @('--headless','--fixed-fps','60','--script','res://rubble.gd') 'RUBBLE_STACK bodies=31'
    }
    $run = @('--no-focus','--resolution','1920x1080','--disable-vsync','--rendering-method','forward_plus',
             '--rendering-driver','vulkan','--quit-after','2000','--','--map=0','--autoraid','--bot=0:god;160:quit')
    if ($PropsOnly) {
        Invoke-AfterRainTest 'study' ($run + @('--rain-study','--rain-props')) 'STUDY_COMPLETE'
        return
    }
    if ($Regions -or $Lighting -or $Detail -or $Motion -or $Wild -or $Velocity -or $Optics -or $Flow -or $Damage -or $Buildings -or $Bearing) {
        $record = @('--no-focus','--resolution','1280x720','--disable-vsync','--audio-driver','Dummy',
                    '--rendering-method','forward_plus','--rendering-driver','vulkan','--quit-after','1800','--fixed-fps','30','--','--autoraid')
    }
    if ($Regions) {
        foreach ($level in 1,3,2,0) {
            Invoke-AfterRainTest "region$level" ($record + @("--map=$level",'--bot=0:god;160:quit','--rain-fixed-sun','--rain-regions')) "REGION_OK $level"
        }
        if ((Get-ChildItem -LiteralPath $Output -Filter 'map?_?.png').Count -ne 8) { throw 'Missing region views' }
        if (!$Lighting -and !$Detail -and !$Motion -and !$Wild -and !$Velocity -and !$Optics -and !$Flow -and !$Damage -and !$Buildings -and !$Bearing -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
    }
    if ($Lighting -or $Detail) {
        $lightRun = $record -replace '^1280x720$', '1440x810'
        $lightRun += @('--map=0','--bot=0:god;160:quit','--rain-study','--rain-fixed-sun')
        if ($Detail) {
            Invoke-AfterRainTest 'detail' ($lightRun + '--rain-detail') 'STUDY_COMPLETE 13'
        } else {
            Invoke-AfterRainTest 'lighting' ($lightRun + '--rain-lighting') 'STUDY_COMPLETE 7'
        }
        if (!$Bearing -and !$Buildings -and !$Damage -and !$Flow -and !$Optics -and !$Velocity -and !$Wild -and !$Motion -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
    }
    if ($Bearing) {
        foreach ($take in 'bay','corner','upper','edge') {
            New-Item -ItemType Directory -Path "$Output/$take" | Out-Null
            Invoke-AfterRainTest $take ($record + @('--map=0','--bot=0:god;160:quit','--rain-buildings',"--bearing=$take")) "BEARING_OK $take"
            if ((Get-ChildItem -LiteralPath "$Output/$take" -Filter '*.jpg').Count -ne 120) { throw "Incomplete $take capture" }
        }
        if (!$Buildings -and !$Damage -and !$Flow -and !$Optics -and !$Velocity -and !$Wild -and !$Motion -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
    }
    if ($Buildings) {
        foreach ($level in 0,1,2,3) {
            Invoke-AfterRainTest "member$level" ($record + @("--map=$level",'--bot=0:god;160:quit','--rain-buildings')) "BUILDINGS_OK level=$level"
        }
        if (!$Damage -and !$Flow -and !$Optics -and !$Velocity -and !$Wild -and !$Motion -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
    }
    if ($Damage) {
        New-Item -ItemType Directory -Path "$Output/collapse" | Out-Null
        foreach ($level in 0,2) {
            New-Item -ItemType Directory -Path "$Output/damage$level" | Out-Null
            Invoke-AfterRainTest "damage$level" ($record + @("--map=$level",'--bot=0:god;160:quit','--rain-damage')) 'DAMAGE_OK'
        }
        if ((Get-ChildItem -LiteralPath "$Output/collapse" -Filter '*.jpg').Count -ne 240) { throw 'Missing collapse frames' }
        if ((Get-ChildItem -LiteralPath $Output -Filter 'pile_*.jpg').Count -ne 90) { throw 'Missing pile frames' }
        if (!$Flow -and !$Optics -and !$Velocity -and !$Wild -and !$Motion -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
    }
    if ($Flow) {
        foreach ($level in 0,2) {
            New-Item -ItemType Directory -Path "$Output/flow$level" | Out-Null
            Invoke-AfterRainTest "flow$level" ($record + @("--map=$level",'--bot=0:god;160:quit','--rain-flow')) 'FLOW_OK'
            if ((Get-ChildItem -LiteralPath "$Output/flow$level" -Filter '*.jpg').Count -ne 150) { throw 'Missing flow frames' }
        }
        if (!$Optics -and !$Velocity -and !$Wild -and !$Motion -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
    }
    if ($Optics) {
        New-Item -ItemType Directory -Path "$Output/glass" | Out-Null
        New-Item -ItemType Directory -Path "$Output/rays" | Out-Null
        New-Item -ItemType Directory -Path "$Output/adapt" | Out-Null
        $look = '--bot=0:god;5.85:tp=419,0.04,418;5.86:yaw=1.57;5.87:pitch=-0.225;6.67:b+R;160:quit'
        Invoke-AfterRainTest 'optics' ($record + @('--map=0',$look,'--rain-optics')) 'OPTICS_OK'
        if ((Get-ChildItem -LiteralPath "$Output/glass" -Filter '*.jpg').Count -ne 105) { throw 'Missing window frames' }
        if ((Get-ChildItem -LiteralPath "$Output/rays" -Filter '*.jpg').Count -ne 180) { throw 'Missing shaft frames' }
        if ((Get-ChildItem -LiteralPath "$Output/adapt" -Filter '*.jpg').Count -ne 180) { throw 'Missing exposure frames' }
        if (!$Velocity -and !$Wild -and !$Motion -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
    }
    if ($Velocity) {
        New-Item -ItemType Directory -Path "$Output/velocity" | Out-Null
        $route = '--bot=0:god;5.85:tp=421,0.12,418;5.86:yaw=1.570796;5.87:pitch=0;6.51:k+W;7.02:k+Ctrl;8.46:k-Ctrl;8.52:k-W;160:quit'
        Invoke-AfterRainTest 'velocity' ($record + @('--map=0',$route,'--rain-velocity')) 'VELOCITY_OK'
        if (!$Wild -and !$Motion -and !$Study -and !$CompareFeatures -and !$WeatherOnly) { return }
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
