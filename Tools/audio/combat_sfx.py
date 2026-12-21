# The combat sounds, cut from free packs into Assets/ThirdParty/SFX/Combat (local only, like every other asset):
#   Shot_*     Michel Baradari, "Chaingun, pistol, rifle, shotgun shots" (CC-BY 3.0: credited in the game)
#   Swing_*    artisticdude, "Swishes Sound Pack" (CC0), the blade's with Kenney's knife slice over it
#   Hit_*      Kenney, "RPG Audio" (CC0)
#   Voice_*    Ogrebane, "Monster Sound Effects 2" and "Monster Sound Pack, Volume 1" (CC0)
#   Boom_*     phoenix1291, "Sound effects Pack 2" (CC0)
# Every sound starts on its first sample (a lead-in is a shot heard late) and holds one event: the rifle's is one
# round whose tail is gone before the next, where the recording it replaces was a burst of eight played per round.
# NightOwlGameSetup picks them up by the start of their names. Needs ffmpeg and tar on the PATH.
#
#   python Tools/audio/combat_sfx.py
import os, subprocess, tempfile, urllib.parse, urllib.request, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, 'Assets', 'ThirdParty', 'SFX', 'Combat')
CACHE = os.path.join(tempfile.gettempdir(), 'nightowl_sfx')
OGA = 'https://opengameart.org/sites/default/files/'
RATE = 44100


def pack(archive):
    """The folder an OpenGameArt archive unpacks to, fetched once."""
    folder = os.path.join(CACHE, os.path.splitext(archive)[0])
    if not os.path.isdir(folder):
        os.makedirs(CACHE, exist_ok=True)
        local = os.path.join(CACHE, archive)
        if not os.path.exists(local):
            req = urllib.request.Request(OGA + urllib.parse.quote(archive), headers={'User-Agent': 'Mozilla/5.0'})
            with open(local, 'wb') as f: f.write(urllib.request.urlopen(req, timeout=300).read())
        os.makedirs(folder)
        subprocess.run(['tar', '-xf', local, '-C', folder], check=True)   # bsdtar reads zip and 7z alike
    return folder


def load(folder, name):
    """One file of a pack, wherever the archive put it, as mono floats."""
    path = next(os.path.join(d, f) for d, _, fs in os.walk(folder) if '__MACOSX' not in d for f in fs if f.lower() == name.lower())
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-f', 'f32le', '-ac', '1', '-ar', str(RATE), '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).copy()


def shape(x, length=None, hold=0.0, tau=None):
    """From its first sample to its last (or `length` seconds), dying away after `hold` with time constant `tau`."""
    loud = np.nonzero(np.abs(x) > 0.05 * np.abs(x).max())[0]
    start = max(0, loud[0] - RATE // 1000)
    x = x[start:start + int(length * RATE) if length else loud[-1] + RATE // 20]
    if tau:
        x = x * np.exp(-np.maximum(0.0, np.arange(len(x)) / RATE - hold) / tau)
    fade = min(len(x) // 4, RATE * 15 // 1000)
    x[-fade:] *= np.linspace(1.0, 0.0, fade)
    x[:RATE // 1000] *= np.linspace(0.0, 1.0, RATE // 1000)
    return x.astype(np.float32)


def pitch(x, k):
    """Played k times as fast."""
    return np.interp(np.arange(int(len(x) / k)) * k, np.arange(len(x)), x).astype(np.float32)


def mix(a, b, gain):
    """b laid over a at `gain`."""
    out = np.zeros(max(len(a), len(b)), np.float32)
    out[:len(a)] += a
    out[:len(b)] += b * gain
    return out


def save(name, x, rms=None):
    """16-bit mono, the peak at -1 dB; voices are first brought to one loudness (`rms`)."""
    if rms: x = x * (rms / np.sqrt(np.mean(x ** 2)))
    x = x * min(1.0, 0.89 / np.abs(x).max()) if rms else x * (0.89 / np.abs(x).max())
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((x * 32767).astype('<i2').tobytes())
    print(f'{name:16s} {len(x) / RATE:.2f} s  rms {np.sqrt(np.mean(x ** 2)):.3f}')


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    shots = pack('shots.7z')
    # the rifle fires eight a second: its crack and body, 20 dB down by the next round so each is heard on its own
    # (the file's own tail goes on into the working of a bolt); the pistols four a second
    save('Shot_Rifle', shape(load(shots, 'rifle.wav'), 0.25, hold=0.02, tau=0.05))
    save('Shot_Pistol', shape(load(shots, 'pistol.wav'), 0.4, hold=0.04, tau=0.09))
    save('Shot_Shotgun', shape(load(shots, 'shotgun.wav')))                            # the blast, then the pump
    save('Shot_Heavy', shape(load(shots, 'rifle.wav'), 0.62, hold=0.25, tau=0.2))      # one big round, up to the bolt

    # a grenade: the crack of one blast over the weight of another, each brought to full scale first (the blast the
    # game had was sub-bass alone, 70 ms late: nothing at all on small speakers)
    blasts = pack('Sound effects Pack 2.zip')
    crack, weight = (shape(load(blasts, f'Explosion {n} - Sound effects Pack 2.wav')) for n in (5, 7))
    save('Boom_Grenade', mix(crack / np.abs(crack).max(), weight / np.abs(weight).max(), 0.8))
    save('Boom_Small', shape(load(blasts, 'Explosion 9 - Sound effects Pack 2.wav'), 0.3, hold=0.03, tau=0.08))   # a body bursting, several a second

    swishes, rpg = pack('swishes.zip'), pack('RPGsounds_Kenney.zip')
    for i, n in enumerate((10, 11, 12, 13)):
        save(f'Swing_Fist_{i + 1:02d}', shape(load(swishes, f'swish-{n}.wav')))
    # a blade: the heavy swish for the weight of the cut, the slice for its edge
    slice_ = shape(load(rpg, 'knifeSlice.ogg'), 0.3)
    for i, (n, k) in enumerate(((3, 1.0), (7, 1.12), (9, 0.9))):
        save(f'Swing_Blade_{i + 1:02d}', mix(shape(load(swishes, f'swish-{n}.wav')), pitch(slice_, k), 0.5))
    # a blow or a round landing on a body, over the game's low thud
    chop = shape(load(rpg, 'chop.ogg'))
    for i, k in enumerate((0.92, 1.0, 1.08)):
        save(f'Hit_Smack_{i + 1:02d}', pitch(chop, k))

    low, hiss = pack('monster_sfx_pack_2.zip'), pack('monster-sounds-volume-2.zip')
    for i, n in enumerate((1, 3, 4, 7, 9, 14, 15, 16)):       # the long low ones: a body wandering
        save(f'Voice_Growl_{i + 1:02d}', shape(load(low, f'monster-{n}.wav')), rms=0.2)
    for i, (folder, n) in enumerate(((low, 10), (low, 12), (low, 17), (hiss, 4), (hiss, 5), (hiss, 7), (hiss, 8))):   # short and sharp: about to swing
        save(f'Voice_Snarl_{i + 1:02d}', shape(load(folder, f'monster-{n}.wav')), rms=0.2)
    for i, n in enumerate((2, 5, 6, 8, 11, 13)):              # short and low: going down
        save(f'Voice_Death_{i + 1:02d}', shape(load(low, f'monster-{n}.wav')), rms=0.2)
