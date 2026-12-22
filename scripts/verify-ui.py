"""Validate local screen and presentation links before a Unity import."""
from pathlib import Path
import re


def guid(asset):
    meta = Path(str(asset) + '.meta')
    match = re.search(r'^guid: ([a-f0-9]{32})$', meta.read_text(encoding='utf-8'), re.M)
    if not match or not asset.is_file():
        raise ValueError(f'Missing asset or GUID: {asset}')
    return match[1]


assets = Path(__file__).resolve().parents[1] / 'Assets'
screens = assets / 'KedUI/Screens'
scene = (assets / 'Cycle/Scenes/Cycle.unity').read_text(encoding='utf-8')
canvas = scene
views = [p.parent.parent / 'Scripts' / (p.stem + '.cs')
         for p in screens.glob('*/Prefabs/*.prefab') if p.stem != 'KedOptionItem']
cycle = {'Title', 'Harbor', 'Ending', 'Problem', 'Settings'}
for folder in sorted(cycle):
    views.append(assets / 'KedUI' / folder / 'Scripts' / f'Cycle{folder}.cs')
title_prefab = assets / 'KedUI/Title/Prefabs/CycleTitle.prefab'
docs = re.split(r'(?=^--- !u!)', scene, flags=re.M)
hosts = [doc for doc in docs if '  presentations:\n' in doc]
if len(hosts) != 1 or scene.count('  _kedUI: {fileID: ' + hosts[0].split()[2][1:] + '}') != 1:
    raise ValueError('Expected one scene host bound to the bootstrap')
layer = re.search(r'^  rootLayer: \{fileID: (-?\d+)\}', hosts[0], re.M)
instances = [doc for doc in docs if 'm_SourcePrefab: {fileID: 100100000, guid: ' + guid(title_prefab) in doc]
if not layer or len(instances) != 1 or 'm_TransformParent: {fileID: ' + layer[1] + '}' not in instances[0]:
    raise ValueError('Expected one title prefab instance on RootLayer')
# Only the host array counts. Other serialized references cannot supply a missing binding.
blocks = re.findall(r'^  presentations:\n((?:  - [^\n]*\n)+)', canvas, re.M)
if len(blocks) != 1:
    raise ValueError('Expected one KedUIHost presentations array')
registered = re.findall(r'^  - \{fileID: 11400000, guid: ([a-f0-9]{32}), type: 2\}$', blocks[0], re.M)
if len(registered) != len(blocks[0].splitlines()) or len(set(registered)) != len(registered):
    raise ValueError('Missing or duplicate Presentation reference')
keys = set()
for script in views:
    match = re.search(r'UIViewKey\("([^"]+)"\)', script.read_text(encoding='utf-8-sig'))
    if not match:
        raise ValueError(f'Missing view key: {script}')
    prefab = script.parent.parent / 'Prefabs' / (script.stem + '.prefab')
    body = prefab.read_text(encoding='utf-8')
    owner = (prefab.parent / 'RecordPanel.prefab').read_text(encoding='utf-8') if prefab.stem.endswith('Page') else canvas
    if owner.count('m_SourcePrefab: {fileID: 100100000, guid: ' + guid(prefab)) != 1:
        raise ValueError(f'Missing or duplicate prefab: {prefab}')
    key = match[1]
    if key in keys:
        raise ValueError(f'Duplicate view key: {key}')
    keys.add(key)
    if body.count('m_Script: {fileID: 11500000, guid: ' + guid(script)) != 1:
        raise ValueError(f'Missing or duplicate script link: {script}')
    spec = script.parent.parent / 'Presentation' / (key + 'Presentation.asset')
    if guid(spec) not in registered:
        raise ValueError(f'Unregistered Presentation: {spec}')
    if not any(line.strip() == 'presentationId: ' + key
               for line in spec.read_text(encoding='utf-8').splitlines()):
        raise ValueError(f'Presentation key mismatch: {spec}')

for name in cycle:
    if 'Cycle.' + name not in keys:
        raise ValueError(f'Missing Cycle screen: {name}')
if len(registered) != len(keys):
    raise ValueError('Presentation without a matching screen')
if 'Ked.PlayScreen' not in keys:
    raise ValueError('PlayScreen is missing')
print(f'Checked {len(keys)} local screen bindings')
