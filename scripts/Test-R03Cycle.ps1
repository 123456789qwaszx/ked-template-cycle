#requires -Version 7.6
param(
    [string]$Library = "$PSScriptRoot/../../ked-launcher/lib/R03/St.Authoring.dll",
    [string]$Docs = "$PSScriptRoot/../../ked-launcher/docs/R03",
    [string]$Template,
    [string]$CheckMaterial,
    [string]$Output
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/CycleAssets.ps1"
Initialize-CycleKeys $Library
$repo = (Resolve-Path "$PSScriptRoot/..").Path
# Source inspection runs on the package builder's private copy, never in the source tree.
if ($CheckMaterial) {
    $temp = [IO.Directory]::CreateTempSubdirectory('Cycle 검사 ')
    try {
        $root = Join-Path $temp.FullName 'material'
        Copy-Item -LiteralPath $CheckMaterial -Destination $root -Recurse
        $meta = Get-Content "$Docs/../L08/fixtures/cycle/ked-project.json" -Raw | ConvertFrom-Json
        $meta.projectId = [guid]::NewGuid().ToString('N')
        $meta | ConvertTo-Json | Set-Content "$root/ked-project.json" -Encoding utf8NoBOM
        $paths = @(Get-CyclePaths $root (Get-CycleUsage $root))
        "PASS Cycle package material $(Split-Path $CheckMaterial -Leaf) assets=$($paths.Count)"
    }
    finally { $temp.Delete($true) }
    return
}
if (!$Output) { $Output = Join-Path $repo "Builds/R03/검사 $([guid]::NewGuid().ToString('N'))" }
$work = (New-Item -ItemType Directory -Path $Output).FullName
$keys = Get-Content "$Docs/fixtures/keys.json" -Raw | ConvertFrom-Json
function Assert-Rejected([scriptblock]$Check,[string]$Pattern) {
    try { & $Check | Out-Null }
    catch {
        if ($_.Exception.Message -notmatch $Pattern) { throw }
        return
    }
    throw "Accepted invalid input $Pattern"
}
function Write-JsonFile($File,$Data) {
    $Data | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $File -Encoding utf8NoBOM
}
function Compose-Cycle($Root) {
    $stage = "$Root/story/staging"
    $settings = [St.Authoring.Composing.ComposeSettings]::Load($stage)
    $data = [St.Authoring.Composing.ComposeFolder]::Run($stage, $settings, $false, [Ked.Presentation.Core.StageCommandSpecTable]::Default)
    if (!$data.Result.Ok -or $data.Held) { throw "Composition blocked $($data.Result.Errors) $($data.Files)" }
    if ($data.scenes -ne 8 -or $data.lines -ne 36) { throw 'Cycle dialogue changed' }
}
if ($Template) {
    $manifest = Join-Path $Template 'ked-template.json'
    $info = Get-Content $manifest -Raw | ConvertFrom-Json
    $fingerprint = (Get-FileHash $manifest).Hash.ToLowerInvariant()
    $dll = Get-ChildItem "$Template/Player" -Filter Ked.AssetKeys.dll -Recurse
    if (@($dll).Count -ne 1 -or (Get-FileHash $dll.FullName).Hash -ne
        (Get-FileHash (Join-Path (Split-Path $Library) 'Ked.AssetKeys.dll')).Hash) { throw 'Player DLL' }
    $sources = @("$Template/Starter","$Template/sample-project")
} else {
    $sources = @("$repo/sample-project")
}
foreach ($source in $sources) {
    $name = Split-Path $source -Leaf
    $root = Join-Path $work $name
    Copy-Item -LiteralPath $source -Destination $root -Recurse
    if ($Template) {
        $meta = @{format='ked-project/2'; name=$info.name; template=@{ id=$info.templateId; version=$info.version
            fingerprint=$fingerprint; contentVersion=$info.contentVersion; saveVersion=$info.saveVersion }}
    } else {
        $meta = Get-Content "$Docs/../L08/fixtures/cycle/ked-project.json" -Raw | ConvertFrom-Json -AsHashtable
    }
    $meta.projectId = [guid]::NewGuid().ToString('N')
    Write-JsonFile "$root/ked-project.json" $meta
    $original = Get-CycleUsage $root
    $paths = @(Get-CyclePaths $root $original)
    if ($paths.Count -ne 6) { throw "Unexpected Cycle file count $paths" }
    Write-JsonFile "$work/$name.json" $original
    Compose-Cycle $root
    if ((Get-CycleFingerprint $root) -cne $original.fingerprint) { throw 'Recomposition mismatch' }
    "PASS $name scripts=$($original.scripts) assets=$($paths.Count) fingerprint=$($original.fingerprint)"
}
# Change staging only. The harbor picture must now be retained solely by the template.
$images = @('backgrounds/library.png','backgrounds/cafe.png','audio/page.wav','audio/tide.wav',
    'portraits/seoha/a/01.png','backgrounds/library.png','backgrounds/cafe.png','backgrounds/library.png')
for ($i=0; $i -lt $keys.valid.Count; $i++) {
    $dest = Join-Path $root $keys.valid[$i][1]
    [void][IO.Directory]::CreateDirectory((Split-Path $dest))
    Copy-Item -LiteralPath "$root/assets/$($images[$i])" -Destination $dest
}
$frame = "$root/assets/emojis/한글/Heart.PNG"
[void][IO.Directory]::CreateDirectory((Split-Path $frame))
Copy-Item "$root/assets/backgrounds/library.png" $frame
$emojis = @{
    schema='emojis/2'; fps=30; emojis=@(@{
        name='spark'; rigs=@(@{name='body';sprite='red/heart'}); hold='hold'
        clips=@(@{name='hold';length=12;tracks=@(@{
            rig='body';channel='sprite';keys=@(@{f=0;s='red/heart'},@{f=6;s='한글/heart'})
        })})
    })
}
Write-JsonFile "$root/game/emojis.json" $emojis
foreach ($file in Get-ChildItem "$root/story/staging" -Filter '*.yarn') {
    $text = [IO.File]::ReadAllText($file.FullName).Replace('bg_main harbor','bg_main school/room')
    if ($file.Name.StartsWith('ch_open_')) {
        $text = $text.Replace('bgm tide 1s','bgm summer 0.5s').Replace('sfx page',@"
sfx se/bell>>
<<at in bg_sprite bg_main night/room>>
<<at in slot s1>>
<<at in cast s1 mina a 1>>
<<at in popup stage01 school/room>>
<<at in popup_close stage01>>
<<at in cutin_open stage01 전투/flash>>
<<at in cutin_close stage01
"@)
    }
    [IO.File]::WriteAllText($file.FullName,$text)
}
Compose-Cycle $root
$usage = Get-CycleUsage $root
Write-JsonFile "$work/extended.json" $usage
$paths = @(Get-CyclePaths $root $usage)
if ($usage.uses.name -ccontains 'harbor' -or $paths -cnotcontains 'assets/backgrounds/harbor.png' -or
    $paths -cnotcontains 'assets/emojis/한글/Heart.PNG') { throw 'Non-script asset lost' }
foreach ($row in $keys.valid) {
    if ($paths -cnotcontains $row[1]) { throw "Path spelling lost $row" }
}
$stale = $usage | Select-Object *
$stale.Fingerprint = "0" * 64
Assert-Rejected { Get-CyclePaths $root $stale } "stale"
Assert-Rejected { Get-CyclePaths $root $original } "stale"
$foreign = $usage | Select-Object *
$foreign.ProjectId = [guid]::NewGuid().ToString("N")
Assert-Rejected { Get-CyclePaths $root $foreign } "stale"
$declaration = "$root/game/template-assets.json"
$bytes = [IO.File]::ReadAllBytes($declaration)
try {
    $doc = Get-Content $declaration -Raw | ConvertFrom-Json
    $doc.templateId = 'ked-template-classic'
    Write-JsonFile $declaration $doc
    Assert-Rejected { Get-CyclePaths $root $usage } 'Invalid Cycle'
    $doc.templateId = 'ked-template-cycle'
    $doc.assets += $doc.assets[0]
    Write-JsonFile $declaration $doc
    Assert-Rejected { Get-CyclePaths $root $usage } 'Duplicate template'
    $doc.assets = @()
    Write-JsonFile $declaration $doc
    Assert-Rejected { Get-CyclePaths $root $usage } 'Missing CycleLandscape'
    [IO.File]::Delete($declaration)
    Assert-Rejected { Get-CyclePaths $root $usage } 'template-assets.json'
} finally { [IO.File]::WriteAllBytes($declaration,$bytes) }
foreach ($relative in 'assets/emojis/red/heart.png','assets/emojis/한글/Heart.PNG','assets/backgrounds/harbor.png') {
    $path = Join-Path $root $relative
    [IO.File]::Move($path,"$path.off")
    try { Assert-Rejected { Get-CyclePaths $root $usage } 'missing or noncanonical' }
    finally { [IO.File]::Move("$path.off",$path) }
}
$duplicate = "$root/assets/portraits/Mina/a/01.png"
[IO.File]::Copy("$root/assets/portraits/Mina/a/1.png",$duplicate)
try { Assert-Rejected { Get-CyclePaths $root $usage } 'Duplicate Portrait' }
finally { [IO.File]::Delete($duplicate) }
$intro = (Get-Item "$root/game/script/ch_open*.yarn").FullName
$bytes = [IO.File]::ReadAllBytes($intro)
try {
    [IO.File]::WriteAllText($intro,[IO.File]::ReadAllText($intro).Replace('bgm summer','bgm audio/summer'))
    Assert-Rejected { Get-CycleUsage $root } 'audio/summer'
} finally { [IO.File]::WriteAllBytes($intro,$bytes) }
$paths = @(Get-CyclePaths $root (Get-CycleUsage $root))
"PASS keys, stale responses, missing declarations, duplicate keys, emoji frames, audio rejection and recovery"
# A test content archive only. Keep optional assets reviewed for this fixture separate from UI.
$dist = (New-Item -ItemType Directory "$work/Content").FullName
$meta.distribution = $true
Write-JsonFile "$dist/ked-project.json" $meta
Copy-Item "$root/game" $dist -Recurse
foreach ($p in $paths + 'assets/portraits/seoha/character.json') {
    [void][IO.Directory]::CreateDirectory((Split-Path "$dist/$p"))
    [IO.File]::Copy("$root/$p","$dist/$p")
}
[IO.Compression.ZipFile]::CreateFromDirectory($dist,"$work/Content.zip")
[IO.Compression.ZipFile]::ExtractToDirectory("$work/Content.zip","$work/압축 해제")
foreach ($p in $paths) {
    if ((Get-FileHash -LiteralPath "$root/$p").Hash -ne (Get-FileHash -LiteralPath "$work/압축 해제/$p").Hash) { throw $p }
}
"PASS ZIP paths=$($paths.Count) $work"
