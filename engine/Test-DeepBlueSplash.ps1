# Check all three boot paths without changing the user's project list.
[CmdletBinding()]
param([string] $Editor = (Join-Path $PSScriptRoot 'godot/bin/godot.windows.editor.x86_64.mono.console.exe'))
$ErrorActionPreference = 'Stop'
$Editor = (Resolve-Path -LiteralPath $Editor).Path
$dir = Join-Path $PSScriptRoot ('.build/boot-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$project = (New-Item -ItemType Directory -Path "$dir/project" -Force).FullName
$oldAppData = $env:APPDATA
try {
    $env:APPDATA = (New-Item -ItemType Directory -Path "$dir/profile").FullName
    Set-Content -LiteralPath "$project/project.godot" -Encoding utf8 -Value @(
        'config_version=5', '[application]', 'config/name="DeepBlueBootTest"', 'run/main_scene="res://main.tscn"'
    )
    Set-Content -LiteralPath "$project/main.tscn" -Encoding utf8 -Value @(
        '[gd_scene format=3]', '', '[node name="GameBootTest" type="Node"]'
    )
    foreach ($mode in 'editor','project-manager','game') {
        $options = @('--path',$project,'--no-focus','--verbose','--audio-driver','Dummy','--resolution','960x540','--quit-after','3')
        if ($mode -eq 'editor') {
            # Allow the first editor documentation scan to finish before shutdown.
            $options[-1] = '150'
            $options += @('--lsp-port','35271','--dap-port','35272','--max-fps','60')
        }
        if ($mode -ne 'game') { $options += "--$mode" }
        $log = "$dir/$mode.log"
        & $Editor @options *> $log
        $result = $LASTEXITCODE
        $text = Get-Content -LiteralPath $log -Raw
        $branded = $text.Contains('Main: Deep Blue editor splash')
        Write-Output "$mode exit=$result branded=$branded log=$log"
        if ($result -or $branded -ne ($mode -ne 'game') -or $text -match '(?m)^(?:SCRIPT |SHADER )?ERROR:') {
            throw "Unexpected boot path. See $log"
        }
    }
} finally {
    $env:APPDATA = $oldAppData
}
