#requires -Version 7.5
param(
    [Parameter(Mandatory)][string]$Template,
    [string]$Docs = "$PSScriptRoot/../../ked-launcher/docs/L08"
)
$ErrorActionPreference = 'Stop'
$Template = (Resolve-Path $Template).Path
$manifest = Join-Path $Template 'ked-template.json'
$package = Get-Content $manifest -Raw | ConvertFrom-Json
$managed = Join-Path $Template 'Player/KedPlayer_Data/Managed'
foreach ($dll in 'Ked.Presentation.Core','Ked.Presentation.Playback','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$managed/$dll.dll")
}
$features = [CycleBootstrap].GetField('Features','NonPublic,Static').GetValue($null)
if ($package.templateId -cne 'ked-template-cycle' -or $features -ccontains 'previewStart' -or
    $features -cnotcontains 'schedule' -or (Compare-Object $features $package.features -CaseSensitive)) {
    throw 'Cycle package features differ from the Player'
}

$root = [IO.Directory]::CreateTempSubdirectory('Cycle 검사 ').FullName
try {
    Copy-Item "$Template/sample-project/game" $root -Recurse
    $info = @{
        format = 'ked-project/2'
        name = $package.name
        projectId = [guid]::NewGuid().ToString('N')
        template = @{
            id = $package.templateId
            version = $package.version
            fingerprint = (Get-FileHash $manifest).Hash.ToLowerInvariant()
            contentVersion = $package.contentVersion
            saveVersion = $package.saveVersion
        }
    }
    $cases = Get-Content "$Docs/examples/cli.json" -Raw | ConvertFrom-Json
    if ($cases.Count -ne 17) { throw 'CLI case count' }
    foreach ($case in $cases) {
        if ($case.distribution) { $info.distribution = $true }
        else { $info.Remove('distribution') }
        $info | ConvertTo-Json | Set-Content "$root/ked-project.json" -Encoding utf8NoBOM
        $argv = [string[]]($case.argv | ForEach-Object {
            switch -CaseSensitive ($_) {
                'D:\KED\야간 열차' { $root }
                'line:demo_001' { 'line:cy_meet_004' }
                'actor' { 'seoha' }
                'room' { 'harbor' }
                default { $_ }
            }
        })
        $expect = $case.accept -and $argv -cnotcontains 'previewStart'
        try {
            $launch = [TemplateLaunch]::Resolve($argv, $package.templateId, $package.version, $features, 1, 1)
            $accepted = $true
        }
        catch [IO.InvalidDataException] { $accepted = $false }
        if ($accepted -ne $expect) { throw "CLI mismatch $argv" }
        if ($accepted) {
            $save = $launch.SaveRoot($root)
            if ($launch.Home) {
                $mode = if ($case.distribution) { 'release' } else { 'studio' }
                $expected = Join-Path $root saves $mode $info.projectId $package.templateId '1'
                if ($save -cne $expected) { throw "Save path $save" }
            } elseif ($save) { throw 'Preview has a save root' }
        }
    }
    'PASS CLI 17 including Cycle previewStart rejection, save roots'
    $scriptPath = Join-Path $root 'game/script'
    $intro = Join-Path $scriptPath 'ch_open_ch_open_scene.yarn'
    $index = Join-Path $scriptPath 'index.json'
    $schedule = Join-Path $root 'game/cycle/schedule.json'
    foreach ($test in @(
        @{ file = $schedule; find = 'ch_open'; replace = 'missing' }
        @{ file = $intro; find = 'cy_open_002'; replace = 'cy_open_001' }
        @{ file = $index; find = 'ch_open.progression.json'; replace = '../ch_open.progression.json' }
        @{ file = $intro }
    )) {
        $file = $test.file
        $original = [IO.File]::ReadAllBytes($file)
        if ($test.find) {
            $changed = [IO.File]::ReadAllText($file).Replace($test.find, $test.replace)
            [IO.File]::WriteAllText($file, $changed)
        } else {
            [IO.File]::Delete($file)
        }
        try {
            [void][ScriptIndex]::Load($root, $true)
            throw "Accepted corrupt input $file"
        }
        catch [IO.InvalidDataException] { }
        if ($test.find) {
            if ([IO.File]::ReadAllText($file) -cne $changed) { throw "Rewrote $file" }
        } elseif (Test-Path $file) { throw "Recreated $file" }
        [IO.File]::WriteAllBytes($file, $original)
        [void][ScriptIndex]::Load($root, $true)
    }
    'PASS missing chapter, duplicate line, traversal, missing Yarn and recovery'
    $display = Get-Content "$Docs/examples/display.json" -Raw | ConvertFrom-Json
    if ($display.cases.Count -ne 9) { throw 'Display case count' }
    $pending = [Newtonsoft.Json.Linq.JObject]::Parse(($display.pending | ConvertTo-Json))
    foreach ($case in $display.cases) {
        $reply = [Newtonsoft.Json.Linq.JObject]::Parse(($case.reply | ConvertTo-Json))
        $used = $case.consumed
        if ([StudioDisplay]::TryConsume($pending,$reply,[ref]$used) -ne $case.accept -or
            [StudioDisplay]::TryConsume($pending,$reply,[ref]$used)) { throw 'Display mismatch' }
    }
    'PASS display 9 and replay rejection'
}
finally {
    [IO.Directory]::Delete($root, $true)
}
