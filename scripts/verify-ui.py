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
screens = assets / 'Cycle/UI/Screens'
scene = (assets / 'Cycle/Scenes/Cycle.unity').read_text(encoding='utf-8')
docs = re.split(r'(?=^--- !u!)', scene, flags=re.M)
hosts = [doc for doc in docs if '  presentations:\n' in doc]
if len(hosts) != 1 or scene.count('  _kedUI: {fileID: ' + hosts[0].split()[2][1:] + '}') != 1:
    raise ValueError('Expected one scene host bound to the bootstrap')

def layer(field):
    match = re.search(r'^  ' + field + r': \{fileID: (-?\d+)\}', hosts[0], re.M)
    if not match or match[1] == '0':
        raise ValueError(f'Missing canvas layer: {field}')
    return match[1]


def check_prefab(prefab, script, is_root):
    body = prefab.read_text(encoding='utf-8')
    tag = 'm_Script: {fileID: 11500000, guid: ' + guid(script)
    if body.count(tag) != 1 or tag in scene:
        raise ValueError(f'Missing or duplicate screen script: {prefab}')
    local = set(re.findall(r'^--- !u!\d+ &(-?\d+)', body, re.M))
    missing = set(re.findall(r'\{fileID: (-?\d+)\}', body)) - local - {'0'}
    if missing:
        raise ValueError(f'Broken local references in {prefab}: {missing}')

    if script.stem.endswith('Page'):
        group = prefab.parent.parent.name
        owner = (prefab.parent / (group + 'Panel.prefab')).read_text(encoding='utf-8')
        parent = None
    else:
        owner = scene
        parent = layer('rootLayer' if is_root else 'panelLayer')
    source = 'm_SourcePrefab: {fileID: 100100000, guid: ' + guid(prefab)
    entries = [doc for doc in owner.split('--- !u!1001 ') if source in doc]
    if len(entries) != 1:
        raise ValueError(f'Expected one instance of {prefab} in its owner')
    match = re.search(r'm_TransformParent: \{fileID: (-?\d+)\}', entries[0])
    if not match or match[1] == '0' or (parent and match[1] != parent):
        raise ValueError(f'Wrong parent for {prefab}')
    if not parent:
        rect = re.search(r'^--- !u!224 &' + match[1] + r'\nRectTransform:.*?^  m_GameObject: \{fileID: (-?\d+)\}',
                         owner, re.M | re.S)
        if not rect or not re.search(r'^--- !u!1 &' + rect[1] + r'\nGameObject:\n(?:(?!^---).)*^  m_Name: PageRoot$',
                                     owner, re.M | re.S):
            raise ValueError(f'Expected a nested page under PageRoot: {prefab}')


# Only the host array counts. Other serialized references cannot supply a missing binding.
blocks = re.findall(r'^  presentations:\n((?:  - [^\n]*\n)+)', scene, re.M)
if len(blocks) != 1:
    raise ValueError('Expected one KedUIHost presentations array')
registered = re.findall(r'^  - \{fileID: 11400000, guid: ([a-f0-9]{32}), type: 2\}$', blocks[0], re.M)
if len(registered) != len(blocks[0].splitlines()) or len(set(registered)) != len(registered):
    raise ValueError('Missing or duplicate Presentation reference')
keys = set()
checked = set()
for script in screens.glob('*/Scripts/*.cs'):
    source = script.read_text(encoding='utf-8-sig')
    match = re.search(r'UIViewKey\("([^"]+)"\)', source)
    # Embedded row/card widgets do not own a Presentation.
    if not match or re.search(r'class\s+\w+\s*:\s*UIBase<', source):
        continue
    key = match[1]
    if key in keys:
        raise ValueError(f'Duplicate view key: {key}')
    keys.add(key)
    prefab = script.parent.parent / 'Prefabs' / (script.stem + '.prefab')
    check_prefab(prefab, script, 'UIRoot<' in source)
    checked.add(prefab)
    spec = script.parent.parent / 'Presentation' / (key + 'Presentation.asset')
    if guid(spec) not in registered:
        raise ValueError(f'Unregistered Presentation: {spec}')
    if not any(line.strip() == 'presentationId: ' + key
               for line in spec.read_text(encoding='utf-8').splitlines()):
        raise ValueError(f'Presentation key mismatch: {spec}')

for name in ('Title', 'Harbor', 'Ending', 'Problem', 'Settings'):
    if 'Cycle.' + name not in keys:
        raise ValueError(f'Missing Cycle screen: {name}')
checked.add(screens / 'Play/Prefabs/KedOptionItem.prefab')
if len(registered) != len(keys):
    raise ValueError('Presentation without a matching screen')
unbound = set(screens.glob('*/Prefabs/*.prefab')) ^ checked
if unbound:
    raise ValueError(f'Unexpected or missing prefabs: {unbound}')
if 'Ked.PlayScreen' not in keys:
    raise ValueError('PlayScreen is missing')
print(f'Checked {len(keys)} local screen bindings')
