# The operatives' bodies: VRoid Studio's alpha-era sample avatars, which the VRoid project released as CC0
# (https://opengameart.org/content/vroid-studio-cc0-models; each file's own VRM licence block allows commercial use,
# modification and redistribution without credit). Per avatar this writes, under Assets/ThirdParty/VRoid/<Name>/:
#   <Name>.fbx     meshes, skeleton and face shape keys (vroid_fbx.py, run in Blender)
#   <tex>.png      the colour texture of every material, at most 1024 px
#   <Name>.json    materials (texture, alpha mode, cutoff), the humanoid bone map and the avatar's own swaying
#                  bones (hair, skirt, sleeves, bust: VRM spring bones with their colliders), read by NightOwlAnimeBodies
#
#   python Tools/models/vroid.py <folder holding the downloaded .vrm files> [--sidecar]
# --sidecar rewrites only the .json files (the FBX and textures stay as they are).
import io, json, os, struct, subprocess, sys
from PIL import Image

BLENDER = r'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe'
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, 'Assets', 'ThirdParty', 'VRoid')
# output name -> source file
MODELS = {
    'Vita': 'AvatarSample_F.vrm',
    'Darkness': 'AvatarSample_D_Darkness.vrm',
    'Shino': 'Sendagaya Shino.vrm',
    'Vivi': 'AvatarSample_E.vrm',
    'Fumiriya': 'Sakurada Fumiriya.vrm',
    'Shibu': 'AvatarSample_D.vrm',
    'Victoria': 'AvatarSample_G.vrm',
}
MAX_TEX = 1024


def read_glb(path):
    with open(path, 'rb') as f:
        magic, _, _ = struct.unpack('<4sII', f.read(12))
        assert magic == b'glTF', path
        n, kind = struct.unpack('<I4s', f.read(8))
        assert kind == b'JSON'
        js = json.loads(f.read(n))
        n, kind = struct.unpack('<I4s', f.read(8))
        assert kind == b'BIN\x00'
        return js, f.read(n)


def convert(name, path, sidecar_only=False):
    js, blob = read_glb(path)
    out = os.path.join(OUT, name)
    os.makedirs(out, exist_ok=True)
    meta = js['extensions']['VRM']['meta']
    assert meta.get('commercialUssageName') == 'Allow', (name, meta)
    written = {}

    def texture(index):
        image = js['textures'][index]['source']
        if image not in written:
            written[image] = f'tex{image:02d}.png'
            if not sidecar_only:
                view = js['bufferViews'][js['images'][image]['bufferView']]
                start = view.get('byteOffset', 0)
                im = Image.open(io.BytesIO(blob[start:start + view['byteLength']])).convert('RGBA')
                if max(im.size) > MAX_TEX:
                    im = im.resize((max(1, im.width * MAX_TEX // max(im.size)), max(1, im.height * MAX_TEX // max(im.size))), Image.LANCZOS)
                im.save(os.path.join(out, written[image]))
        return written[image]

    materials = []
    for m, toon in zip(js['materials'], js['extensions']['VRM']['materialProperties']):
        assert toon['name'] == m['name'], (toon['name'], m['name'])
        pbr = m.get('pbrMetallicRoughness', {})
        tex = pbr.get('baseColorTexture')
        materials.append({
            'name': m['name'],
            'texture': texture(tex['index']) if tex else '',
            'alpha': m.get('alphaMode', 'OPAQUE'),
            'cutoff': m.get('alphaCutoff', 0.5),
            'color': pbr.get('baseColorFactor', [1, 1, 1, 1]),
            # the toon material's own shadow tone and culling (0 = drawn from both sides)
            'shade': toon.get('vectorProperties', {}).get('_ShadeColor', [0.7, 0.7, 0.7, 1])[:3],
            'twoSided': bool(m.get('doubleSided', False)) or toon.get('floatProperties', {}).get('_CullMode', 2) == 0,
        })
    assert len({m['name'] for m in materials}) == len(materials), 'material names must be unique: Unity matches by name'
    human = [{'bone': b['bone'], 'node': js['nodes'][b['node']]['name']} for b in js['extensions']['VRM']['humanoid']['humanBones']]
    # VRM 0.x spring bones: every chain below a root sways; offsets and radii are metres in the avatar's own space
    # (Unity axes, as the format stores them)
    sway = js['extensions']['VRM']['secondaryAnimation']
    xyz = lambda v: [v['x'], v['y'], v['z']]
    assert all(xyz(g['gravityDir']) == [0, -1, 0] for g in sway['boneGroups']), 'NOSpringBones pulls straight down'
    springs = [{'stiffness': g['stiffiness'], 'gravity': g['gravityPower'], 'drag': g['dragForce'], 'radius': g['hitRadius'],
                'roots': [js['nodes'][b]['name'] for b in g['bones']], 'colliders': g['colliderGroups']} for g in sway['boneGroups'] if g['bones']]
    colliders = [{'node': js['nodes'][c['node']]['name'], 'spheres': [{'offset': xyz(s['offset']), 'radius': s['radius']} for s in c['colliders']]} for c in sway['colliderGroups']]
    with open(os.path.join(out, name + '.json'), 'w', encoding='utf-8') as f:
        json.dump({'source': os.path.basename(path), 'title': meta.get('title', ''), 'materials': materials, 'human': human, 'springs': springs, 'colliders': colliders},
                  f, ensure_ascii=False, indent=1)
    if sidecar_only:
        print(name, '|', len(materials), 'materials,', len(human), 'human bones,', len(springs), 'spring groups,', len(colliders), 'collider bones')
        return
    r = subprocess.run([BLENDER, '-b', '--python', os.path.join(os.path.dirname(__file__), 'vroid_fbx.py'), '--', path, os.path.join(out, name + '.fbx')],
                       capture_output=True, text=True, encoding='utf-8', errors='replace')
    lines = [l for l in r.stdout.splitlines() if l.startswith('VROID')]
    assert any(l.startswith('VROID wrote') for l in lines), r.stdout[-2000:] + r.stderr[-2000:]
    assert any(l.startswith('VROID shapes') for l in lines), name + ': no named face shape keys (the eyes would never blink)'
    print(name, '|', len(materials), 'materials,', len(written), 'textures,', len(human), 'human bones |', ' | '.join(lines[:-1]))


if __name__ == '__main__':
    found = {f: os.path.join(d, f) for d, _, fs in os.walk(sys.argv[1]) for f in fs if f.lower().endswith('.vrm')}
    for name, source in MODELS.items():
        convert(name, found[source], '--sidecar' in sys.argv)
