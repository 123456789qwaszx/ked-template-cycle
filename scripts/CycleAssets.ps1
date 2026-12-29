#requires -Version 7.6
# Cycle package inputs only. The Launcher owns selection for arbitrary user projects.
function Initialize-CycleKeys([string]$Library) {
    $runtime = "$PSScriptRoot/../../ked-presentation-runtime/Assets/Ked.Presentation/Core/Ked.AssetKeys.dll"
    $expected = 'DDDF8B7461A3942EADA58F76D7F54BA0BA4B3AD30D648BF899905B12FFE33D38'
    foreach ($dll in $runtime, (Join-Path (Split-Path $Library) 'Ked.AssetKeys.dll')) {
        if ((Get-FileHash -LiteralPath $dll).Hash -cne $expected) { throw "Wrong Ked.AssetKeys.dll: $dll" }
    }
    Add-Type -Path $runtime
    $dir = Split-Path -Parent (Resolve-Path -LiteralPath $Library).Path
    foreach ($name in "Ked.Presentation.Core","St.Spec") { [void][Reflection.Assembly]::LoadFrom("$dir/$name.dll") }
    [void][Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Library).Path)
}

function Get-CycleFingerprint([string]$Root) {
    $scriptDir = "$Root/game/script"
    $index = Get-Content -LiteralPath "$scriptDir/index.json" -Raw | ConvertFrom-Json
    $names = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    foreach ($name in @('index.json') + $index.chapters + @(Get-ChildItem -LiteralPath $scriptDir -File -Filter '*.yarn').Name) {
        if ($name -match '[/\\:]' -or $name -in '.', '..' -or !$names.Add($name)) { throw "Invalid script file $name" }
    }
    $lines = foreach ($name in $names) {
        $hash = (Get-FileHash -LiteralPath "$scriptDir/$name").Hash.ToLowerInvariant()
        "game/script/$name`t$hash`n"
    }
    $bytes = [Text.Encoding]::UTF8.GetBytes($lines -join '')
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
}

function Get-CycleUsage([string]$Root) {
    $before = Get-CycleFingerprint $Root
    $usage = [St.Authoring.Reading.ScriptAssets]::Read($Root, [Ked.Presentation.Core.StageCommandSpecTable]::Default)
    if ($before -cne $usage.fingerprint) { throw 'Script changed during asset inspection' }
    $usage
}

function Get-CyclePaths([string]$Root, $Usage) {
    $project = Get-Content -LiteralPath "$Root/ked-project.json" -Raw | ConvertFrom-Json
    if ($Usage.problems.Count -or
        $Usage.project -cne $Root -or $Usage.projectId -cne $project.projectId -or
        $Usage.scripts -ne @(Get-ChildItem -LiteralPath "$Root/game/script" -File -Filter '*.yarn').Count -or
        $Usage.fingerprint -cne (Get-CycleFingerprint $Root)) { throw 'Wrong or stale script references' }

    $entries = [Collections.Generic.List[ValueTuple[Ked.AssetKeys.AssetKind,string]]]::new()
    $kinds = @{ backgrounds='Background'; portraits='Portrait'; audio='Audio'; emojis='EmojiImage'
                'cutin-panels'='CutInPanel'; popups='Popup' }
    foreach ($file in Get-ChildItem -LiteralPath "$Root/assets" -Recurse -Force) {
        if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked asset $file" }
        if ($file.PSIsContainer) { continue }
        $path = [IO.Path]::GetRelativePath($Root,$file.FullName).Replace('\','/')
        $kind = $kinds[$path.Split('/')[1]]
        if (!$kind) { continue }
        $extension = if ($kind -ceq 'Audio') { '.wav' } else { '.png' }
        if ($file.Extension -ine $extension) { continue }
        $entries.Add([ValueTuple]::Create([Ked.AssetKeys.AssetKind]$kind,$path))
    }
    $index = [Ked.AssetKeys.AssetIndex]::new($entries)
    $paths = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    function Add-CycleKey([string]$kind, [string]$key, [string]$source) {
        $asset = [Ked.AssetKeys.AssetKey]::Parse($kind,$key)
        $path = $index.Resolve($asset)
        if (!$path -or $asset.Kind.ToString() -cne $kind -or $asset.Value -cne $key) {
            throw "$source - missing or noncanonical $kind $key"
        }
        [void]$paths.Add($path)
    }

    $declaration = Get-Content -LiteralPath "$Root/game/template-assets.json" -Raw | ConvertFrom-Json -AsHashtable
    if ($declaration.Count -ne 3 -or $declaration.format -cne 'ked-template-assets/1' -or $declaration.templateId -cne 'ked-template-cycle' -or
        $declaration.templateId -cne $project.template.id -or $declaration.assets -isnot [array]) {
        throw 'Invalid Cycle template-assets.json'
    }
    $declared = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($item in $declaration.assets) {
        if ($item.Count -ne 2 -or $item.key -isnot [string] -or $item.kind -isnot [string]) {
            throw 'Invalid template asset entry'
        }
        if (!$declared.Add("$($item.kind)/$($item.key)")) { throw "Duplicate template key $($item.key)" }
        Add-CycleKey $item.kind $item.key 'template-assets.json'
    }
    foreach ($required in 'Background/harbor','Portrait/seoha/a/01') {
        if (!$declared.Contains($required)) { throw "Missing CycleLandscape declaration $required" }
    }
    foreach ($use in $Usage.uses) {
        if ($null -ne $use.resolved) {
            Add-CycleKey $use.resolved.kind $use.Resolved.Value "$($use.file) $($use.line) $($use.command)"
        }
    }
    if (Test-Path -LiteralPath "$Root/game/emojis.json") {
        $data = Get-Content -LiteralPath "$Root/game/emojis.json" -Raw | ConvertFrom-Json -AsHashtable
        if ($data.schema -cne 'emojis/2' -or $data.emojis -isnot [array]) { throw 'Invalid emojis.json' }
        foreach ($emoji in $data.emojis) {
            foreach ($rig in $emoji.rigs) { Add-CycleKey EmojiImage $rig.sprite "emojis.json $($emoji.name)" }
            foreach ($clip in $emoji['clips']) {
                foreach ($track in $clip.tracks) {
                    if ($track.channel -cne 'sprite') { continue }
                    foreach ($frame in $track['keys']) {
                        Add-CycleKey EmojiImage $frame.s "emojis.json $($emoji.name) $($clip.name)"
                    }
                }
            }
        }
    }
    $paths
}
