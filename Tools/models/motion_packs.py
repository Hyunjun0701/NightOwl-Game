# The operatives' motion sources, fetched into Assets/ThirdParty (local only, like every other art asset):
#   UnityStandardCharacters/   Unity's Standard Assets Characters (Unity Companion License): motion-captured strafe,
#                              jump and fall sets, female and male, each with Unity's own import settings (.meta)
#   Quaternius/UniversalAnimationLibrary/   Universal Animation Library 1 and 2, Standard (CC0): pistol, sword,
#                              slide, roll, throw, hit and death clips
# NightOwlMotion (editor) turns them into the operatives' animator controllers.
#
#   python Tools/models/motion_packs.py
import io, json, os, re, urllib.parse, urllib.request, zipfile
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
THIRD = os.path.join(ROOT, 'Assets', 'ThirdParty')
SAC = 'Unity-Technologies/Standard-Assets-Characters'
SAC_BASE = 'Assets/_Standard Assets/Characters/Animation/'
# the sets the controllers use: 8-way strafing, the plain walk/run/sprint, the jump poses, falling and landing
SAC_KEEP = re.compile(r'^(Female|Male)/(Rig/[^/]+|Animations/(Strafe|Exploration|Aerial|Aerial/Landing)/[^/]+|Animations/Aerial/Jump/Strafe/.+)\.fbx(\.meta)?$')
UAL = {
    'UAL1.fbx': ('https://opengameart.org/sites/default/files/universal_animation_librarystandard.zip', 'Unity/AnimationLibrary_Unity_Standard.fbx'),
    'UAL2.fbx': ('https://opengameart.org/sites/default/files/universal_animation_library_2standard.zip', 'Unity/UAL2_Standard.fbx'),
}


def fetch(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'Mozilla/5.0'}), timeout=120).read()


def standard_characters():
    out = os.path.join(THIRD, 'UnityStandardCharacters')
    tree = json.loads(fetch(f'https://api.github.com/repos/{SAC}/git/trees/master?recursive=1'))['tree']
    paths = [t['path'] for t in tree if t['path'].startswith(SAC_BASE) and SAC_KEEP.match(t['path'][len(SAC_BASE):])]
    assert len(paths) == 148, len(paths)   # 37 clips and their .meta, twice

    def one(path):
        local = os.path.join(out, path[len(SAC_BASE):])
        if os.path.exists(local): return 0
        data = fetch(f'https://raw.githubusercontent.com/{SAC}/master/' + urllib.parse.quote(path))
        os.makedirs(os.path.dirname(local), exist_ok=True)
        with open(local, 'wb') as f: f.write(data)
        return len(data)

    with ThreadPoolExecutor(8) as pool:
        got = sum(pool.map(one, paths))
    with open(os.path.join(out, 'LICENSE.md'), 'wb') as f: f.write(fetch(f'https://raw.githubusercontent.com/{SAC}/master/LICENSE.md'))
    print(f'UnityStandardCharacters: {len(paths)} files, {got / 1e6:.1f} MB fetched')


def animation_library():
    out = os.path.join(THIRD, 'Quaternius', 'UniversalAnimationLibrary')
    os.makedirs(out, exist_ok=True)
    for name, (url, inner) in UAL.items():
        local = os.path.join(out, name)
        if os.path.exists(local): continue
        z = zipfile.ZipFile(io.BytesIO(fetch(url)))
        member = next(n for n in z.namelist() if n.endswith(inner))
        with open(local, 'wb') as f: f.write(z.read(member))
        print(f'UniversalAnimationLibrary: {name} {os.path.getsize(local) / 1e6:.1f} MB')


if __name__ == '__main__':
    standard_characters()
    animation_library()
