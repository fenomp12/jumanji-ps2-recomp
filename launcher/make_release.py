"""Makes the folder and the zip to give away: dist/Jumanji Recomp and dist/JumanjiRecomp.zip.

Nothing of the game goes in: no disc image, no program, no code made from it. app/setup.txt names the program by its SHA-256 and says where in
it the vector unit programs are; the launcher (Setup.cs) does the rest on the player's PC with their own disc.

Needs: the game built here (scripts/port.sh), the tuned runtime (scripts/pgo.sh use) and JumanjiLauncher.exe. Run it with the build tools on
PATH:  python launcher/make_release.py
"""
import glob
import hashlib
import os
import re
import shutil
import subprocess
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = os.path.join(ROOT, 'tools', 'ps2-native-recomp')
NATIVE = os.path.join(REPO, 'build', 'native-jumanji')
RUNTIME = os.path.join(REPO, 'build', 'runtime-pgo-use', 'libps2runtime.a')
GEN = os.path.join(REPO, 'generated', 'jumanji')
GAME = os.path.join(REPO, 'games', 'jumanji')
ELF = 'SLES_543.82'
VERSION = re.search(r'Current = "([0-9.]+)"', open(os.path.join(ROOT, 'launcher', 'Updater.cs'), encoding='utf-8').read()).group(1)
OUT = os.path.join(ROOT, 'dist', 'Jumanji Recomp')
APP = os.path.join(OUT, 'app')
CC = os.path.dirname(os.path.dirname(shutil.which('clang++')))
FLAGS = ['-DPS2_GPU', '-mavx2', '-ffp-contract=off', '-O3', '-DNDEBUG', '-std=gnu++20', '-w']


def put(source, *to):
    target = os.path.join(APP, *to)
    os.makedirs(os.path.dirname(target), exist_ok=True)
    shutil.copy2(source, target)


def run(*command, cwd=None):
    r = subprocess.run(command, cwd=cwd, capture_output=True, text=True, encoding='utf-8', errors='replace')
    if r.returncode:
        sys.exit(' '.join(command)[:300] + '\n' + r.stdout[-2000:] + r.stderr[-2000:])
    return r.stdout + r.stderr


def recipe(elf, memory):
    """a recorded vector unit memory as pieces of the program: at:from:bytes"""
    i, pieces = 0, []
    while i < len(memory):
        if memory[i:i + 8] == b'\0' * 8:
            i += 8
            continue
        best = (0, 0)
        for length in (32, 16, 8):
            at, tries = elf.find(memory[i:i + length]), 0
            while at >= 0 and tries < 40:
                n = 0
                while i + n < len(memory) and at + n < len(elf) and memory[i + n] == elf[at + n]:
                    n += 1
                best = max(best, (n, at))
                at, tries = elf.find(memory[i:i + length], at + 1), tries + 1
            if best[0]:
                break
        if best[0] < 8:
            sys.exit('a vector unit program is not in the game\'s program: it cannot be described')
        n = best[0] // 8 * 8
        pieces.append('%d:%d:%d' % (i, best[1], n))
        i += n
    check = bytearray(len(memory))
    for p in pieces:
        at, source, n = map(int, p.split(':'))
        check[at:at + n] = elf[source:source + n]
    assert bytes(check) == memory
    return pieces


shutil.rmtree(OUT, ignore_errors=True)
os.makedirs(APP)

# --- the plan ---
elf = open(os.path.join(GAME, 'disc', ELF), 'rb').read()
lines = ['# Where the launcher finds the parts of the game in the program on the disc (made by launcher/make_release.py; no game data).',
         'program ' + ELF, 'sha256 ' + hashlib.sha256(elf).hexdigest()]
known = {}
for unit in ('vu0', 'vu1'):
    for path in sorted(glob.glob(os.path.join(GAME, unit, '*.bin'))):
        memory = open(path, 'rb').read()
        if memory not in known:
            known[memory] = recipe(elf, memory)
        lines.append(' '.join(['vu', unit + '/' + os.path.basename(path), str(len(memory))] + known[memory]))
assert os.path.getsize(os.path.join(GAME, 'entries.txt')) == 0, 'entries.txt is not empty: the launcher writes an empty one'
open(os.path.join(APP, 'setup.txt'), 'w', newline='\n').write('\n'.join(lines) + '\n')
open(os.path.join(APP, 'compile.txt'), 'w', newline='\n').write(' '.join(FLAGS) + '\n')

# --- our own programs and the runtime ---
put(os.path.join(NATIVE, 'eerecomp.exe'), 'eerecomp.exe')
put(os.path.join(NATIVE, 'vurecomp.exe'), 'vurecomp.exe')
put(RUNTIME, 'lib', 'libps2runtime.a')
put(os.path.join(REPO, 'third_party', 'wgpu-native', 'lib', 'libwgpu_native.a'), 'lib', 'libwgpu_native.a')
put(os.path.join(REPO, 'third_party', 'sdl2', 'lib', 'libSDL2.dll.a'), 'lib', 'libSDL2.dll.a')
for obj in glob.glob(os.path.join(NATIVE, 'CMakeFiles', 'ps2run.dir', 'host', '*.obj')):
    put(obj, 'lib', 'host', os.path.basename(obj))
for name in ('SDL2.dll', 'dxcompiler.dll', 'dxil.dll'):
    put(os.path.join(NATIVE, name), 'files', name)
put(os.path.join(ROOT, 'launcher', 'switches.txt'), 'files', 'switches.txt')
link = ['-DNDEBUG', '-mwindows', '-static-libgcc', '-static-libstdc++', '-Wl,--stack,16777216', '"{lib}/libps2runtime.a"', '-lwinmm', '"{lib}/libSDL2.dll.a"', '"{lib}/libwgpu_native.a"']
link += ['-l' + x for x in 'ws2_32 userenv ntdll synchronization pthread m kernel32 user32 gdi32 winspool shell32 ole32 oleaut32 uuid comdlg32 advapi32'.split()]
open(os.path.join(APP, 'link.txt'), 'w', newline='\n').write('\n'.join(link) + '\n')

# --- the compiler, cut down to what these files ask for ---
for name in ['clang++.exe', 'clang-23.exe', 'ld.lld.exe', 'libLLVM-23.dll', 'libclang-cpp.dll', 'libc++.dll'] + [os.path.basename(p) for p in glob.glob(os.path.join(CC, 'bin', '*.cfg'))]:
    put(os.path.join(CC, 'bin', name), 'cc', 'bin', name)
# every library those ask for and the compiler's folder has, and what those ask for in turn
waiting, seen = os.listdir(os.path.join(APP, 'cc', 'bin')), set()
while waiting:
    name = waiting.pop()
    if name.lower() in seen or not name.lower().endswith(('.exe', '.dll')):
        continue
    seen.add(name.lower())
    path = os.path.join(CC, 'bin', name)
    if not os.path.isfile(path):
        continue  # one of Windows' own
    put(path, 'cc', 'bin', name)
    waiting += re.findall(r'DLL Name: (\S+)', run('llvm-objdump', '-p', path))
put(os.path.join(CC, 'LICENSE.TXT'), 'licenses', 'llvm-mingw.txt')
for name in ('COPYING.MinGW-w64-runtime.txt', 'COPYING.winpthreads.txt'):
    put(os.path.join(CC, 'x86_64-w64-mingw32', 'share', 'mingw32', name), 'licenses', name)
headers = set()
for source in ['unit_0000.cpp', 'vu1_013.cpp'] + [os.path.basename(p) for p in glob.glob(os.path.join(GEN, '*table.cpp'))]:
    deps = run('clang++', *FLAGS, '-I', os.path.join(REPO, 'runtime', 'include'), '-I', GEN, '-M', os.path.join(GEN, source))
    for word in re.split(r'(?<!\\)\s+', deps.replace('\\\n', ' ').replace('\\\r\n', ' ')):
        path = os.path.normpath(word.replace('\\ ', ' '))
        if path.endswith('.cpp') or path.endswith(':') or not os.path.isfile(path):
            continue
        headers.add(path)
own = os.path.normpath(os.path.join(REPO, 'runtime', 'include'))
for path in sorted(headers):
    if path.lower().startswith(own.lower() + os.sep):
        put(path, 'include', os.path.relpath(path, own))
    elif path.lower().startswith(os.path.normpath(CC).lower() + os.sep):
        put(path, 'cc', os.path.relpath(path, CC))
    elif not path.lower().startswith(os.path.normpath(GEN).lower()):
        sys.exit('unexpected header ' + path)
response = ['"%s"' % o.replace('\\', '/') for o in glob.glob(os.path.join(APP, 'lib', 'host', '*.obj'))]
response += ['"%s"' % o.replace('\\', '/') for o in glob.glob(os.path.join(NATIVE, 'CMakeFiles', 'ps2game.dir', 'generated', 'jumanji', '*.obj'))]
response += [x.replace('{lib}', os.path.join(APP, 'lib').replace('\\', '/')) for x in link]
test = os.path.join(ROOT, 'dist', 'linktest')
open(test + '.rsp', 'w').write('\n'.join(response))
traced = run('clang++', '-v', '@' + test + '.rsp', '-o', test + '.exe')
command = next(l for l in traced.splitlines() if 'ld.lld' in l and ' -o ' in l)
words = [w.strip('"').replace('\\\\', '/').replace('\\', '/') for w in re.findall(r'"[^"]*"|\S+', command)]
folders = [w[2:] for w in words if w.startswith('-L')]
for w in words:
    if w.startswith('-l:'):  # a file by its whole name
        for folder in folders:
            path = os.path.join(folder, w[3:])
            if os.path.isfile(path):
                put(path, 'cc', os.path.relpath(path, CC))
    elif w.startswith('-l'):  # the library this -l finds
        for folder in folders:
            path = next((q for q in (os.path.join(folder, 'lib' + w[2:] + '.dll.a'), os.path.join(folder, 'lib' + w[2:] + '.a')) if os.path.isfile(q)), None)
            if path:
                put(path, 'cc', os.path.relpath(path, CC))
        # (static ones are asked for by -static-libstdc++ with -Bstatic: both kinds go along)
        for folder in folders:
            path = os.path.join(folder, 'lib' + w[2:] + '.a')
            if os.path.isfile(path):
                put(path, 'cc', os.path.relpath(path, CC))
    elif os.path.isfile(w) and os.path.normpath(w).lower().startswith(os.path.normpath(CC).lower() + os.sep) and w.endswith(('.o', '.a')):
        put(w, 'cc', os.path.relpath(w, CC))
for x in (test + '.rsp', test + '.exe'):
    os.remove(x)

# --- papers ---
put(os.path.join(REPO, 'LICENSE'), 'licenses', 'ps2-native-recomp.txt')
for p in glob.glob(os.path.join(REPO, 'third_party', 'dxc', 'LICEN*')):
    put(p, 'licenses', 'dxc-' + os.path.basename(p))
put(os.path.join(REPO, 'runtime', 'src', 'ipu', 'NOTICE'), 'licenses', 'mpeg-tables-play.txt')


def notice(name, text):
    open(os.path.join(APP, 'licenses', name), 'w', encoding='utf-8', newline='\r\n').write(text)


sdl = open(os.path.join(REPO, 'third_party', 'sdl2', 'include', 'SDL2', 'SDL.h'), encoding='utf-8').read()
notice('sdl2.txt', re.sub(r'(?m)^  ', '', sdl[sdl.index('Simple DirectMedia'):sdl.index('*/')]) + '\n(the zlib licence; https://www.libsdl.org)\n')
MIT = '''Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS
IN THE SOFTWARE.
'''
notice('wgpu-native.txt', 'wgpu-native (https://github.com/gfx-rs/wgpu-native) and wgpu (https://github.com/gfx-rs/wgpu), under the MIT licence or the Apache 2.0\n'
       'licence, at your choice; used here under the MIT licence. The Rust libraries inside them are under the same or similar licences.\n\n'
       'Copyright (c) The gfx-rs developers\n\n' + MIT)
assert {'sdl2.txt', 'wgpu-native.txt', 'llvm-mingw.txt', 'ps2-native-recomp.txt', 'dxc-LICENSE-MS.txt', 'mpeg-tables-play.txt'} <= set(os.listdir(os.path.join(APP, 'licenses')))
shutil.copy2(os.path.join(ROOT, 'JumanjiLauncher.exe'), OUT)
open(os.path.join(OUT, 'README.txt'), 'w', encoding='utf-8', newline='\r\n').write('''JUMANJI RECOMP ''' + VERSION + '''
Made by fenomp

1. Unzip this folder anywhere you can write (Desktop, Documents, a games folder). Not in Program Files.
2. Start JumanjiLauncher.exe.
3. Choose your own Jumanji disc image: Jumanji (Europe), SLES-54382, as .iso, .bin + .cue, or .zip.
   The launcher prepares the game once. That takes a few minutes; after that PLAY starts it at once.

Needs: Windows 10 or 11 (64-bit), a processor with AVX2 (most since 2013), a graphics card with Direct3D 12 or Vulkan, 1 GB of free space.

In the game: F1 menu (all settings, keys, saves) - F2 picture style - F5 / F8 quick save / load - F11 full screen.
On a controller: Select, then Start opens the menu.

Windows may warn about the launcher because it is not signed: "More info", then "Run anyway".

The launcher looks for new versions on https://github.com/fenomp12/jumanji-ps2-recomp and installs them when you click Update now. Saves and
options stay. This can be turned off on the System page.

No game data is included here, and the launcher sends none. You need a copy of the game of your own.

Sharing: pass on the .zip you got, not this folder once a game is prepared in it (the "game" folder is made from the disc), and never a
disc image. The licences of the programs used are in app/licenses.
Credits: Jumanji Recomp is made by fenomp, with ps2-native-recomp (Samir Nuri and exoteric33, MIT licence).
This is a fan project. It has nothing to do with Sony, the publisher or the makers of the game; all names belong to their owners.
''')

# --- which engine this is: the launcher makes the game again after an update only when this changed ---
engine = hashlib.sha256()
for d, dirs, fs in os.walk(APP):
    dirs.sort()
    for f in sorted(fs):
        path = os.path.join(d, f)
        if os.path.relpath(path, APP).split(os.sep)[0] != 'licenses':
            engine.update(os.path.relpath(path, APP).replace(os.sep, '/').encode() + b'\0' + hashlib.sha256(open(path, 'rb').read()).digest())
open(os.path.join(APP, 'engine.txt'), 'w', newline='\n').write(engine.hexdigest() + '\n')

total = sum(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(OUT) for f in fs)
bad = [f for d, _, fs in os.walk(OUT) for f in fs if f.lower().endswith(('.iso', '.bin', '.82', '.elf', '.state', '.ps2')) or f.startswith(('unit_', 'vu1_'))]
assert not bad, bad
me = os.path.basename(os.path.expanduser('~')).lower().encode()
told = [f for d, _, fs in os.walk(OUT) for f in fs if not d.startswith(os.path.join(APP, 'cc')) and (b'users/' + me) in open(os.path.join(d, f), 'rb').read().lower().replace(b'\\', b'/')]
assert not told, ('this PC\'s folder names are in', told)
target = os.path.join(ROOT, 'dist', 'JumanjiRecomp.zip')
with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for d, _, fs in os.walk(OUT):
        for f in sorted(fs):
            p = os.path.join(d, f)
            z.write(p, os.path.relpath(p, os.path.dirname(OUT)))
print('folder %.0f MB, zip %.0f MB, %d headers' % (total / 1e6, os.path.getsize(target) / 1e6, len(headers)))
