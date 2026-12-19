"""Publishes the sources and, with them, a release on GitHub.

  python launcher/publish.py        puts the files together in github/, checks them and shows what changed
  python launcher/publish.py --go   the same, then commits, pushes and makes the release with dist/JumanjiRecomp.zip

Only what is listed here is copied. It stops when something from the game, or this PC's folder names, is among it. Needs git and gh (signed in).
"""
import os
import re
import shutil
import subprocess
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ENGINE = os.path.join(ROOT, 'tools', 'ps2-native-recomp')
OUT = os.path.join(ROOT, 'github')
ZIP = os.path.join(ROOT, 'dist', 'JumanjiRecomp.zip')
source = open(os.path.join(ROOT, 'launcher', 'Updater.cs'), encoding='utf-8').read()
VERSION = re.search(r'Current = "([0-9.]+)"', source).group(1)
REPOSITORY = re.search(r'Repository = "([^"]+)"', source).group(1)


def run(*command, cwd=OUT):
    r = subprocess.run(command, cwd=cwd, capture_output=True, text=True, encoding='utf-8', errors='replace')
    if r.returncode:
        sys.exit(' '.join(command)[:200] + '\n' + r.stdout[-2000:] + r.stderr[-2000:])
    return r.stdout.strip()


def put(path, to):
    to = os.path.join(OUT, to)
    os.makedirs(os.path.dirname(to), exist_ok=True)
    shutil.copy2(path, to)


# --- a fresh copy of every file, next to the .git that is there ---
os.makedirs(OUT, exist_ok=True)
if not os.path.isdir(os.path.join(OUT, '.git')):
    run('git', 'init', '-b', 'main')
for name in os.listdir(OUT):
    if name != '.git':
        path = os.path.join(OUT, name)
        shutil.rmtree(path) if os.path.isdir(path) else os.remove(path)
pages = os.path.join(ROOT, 'repo-files')
if os.path.isdir(pages):  # the project's own folder; in a clone these files are already at the top
    for d, _, fs in os.walk(pages):
        for f in fs:
            put(os.path.join(d, f), os.path.relpath(os.path.join(d, f), pages))
for f in os.listdir(os.path.join(ROOT, 'launcher')):
    if f.endswith(('.cs', '.py', '.cmd', '.txt')):
        put(os.path.join(ROOT, 'launcher', f), 'launcher/' + f)
for f in run('git', '-c', 'core.quotepath=off', 'ls-files', '-co', '--exclude-standard', cwd=ENGINE).splitlines():
    if not f.endswith('.log') and os.path.isfile(os.path.join(ENGINE, f)):
        put(os.path.join(ENGINE, f), 'tools/ps2-native-recomp/' + f)

# --- nothing of the game, nothing of this PC ---
me = os.path.basename(os.path.expanduser('~')).lower().encode()
for d, dirs, fs in os.walk(OUT):
    if '.git' in dirs:
        dirs.remove('.git')
    for f in fs:
        path = os.path.join(d, f)
        data = open(path, 'rb').read()
        low = data.lower().replace(b'\\', b'/')
        if f.lower().endswith(('.iso', '.bin', '.cue', '.elf', '.82', '.state', '.ps2', '.exe', '.dll', '.zip')) or f.startswith(('unit_', 'vu1_')) or data[:4] == b'\x7fELF':
            sys.exit('not to be published: ' + path)
        if b'users/' + me in low or b'/c/users' in low and me in low:
            sys.exit('this PC\'s folder names are in ' + path)
        if len(data) > 5 << 20:
            sys.exit('too large for a source: ' + path)
with zipfile.ZipFile(ZIP) as z:
    if not z.read('Jumanji Recomp/README.txt').decode('utf-8').startswith('JUMANJI RECOMP ' + VERSION):
        sys.exit('dist/JumanjiRecomp.zip is another version: build the launcher and run make_release.py first')
log = open(os.path.join(OUT, 'CHANGELOG.md'), encoding='utf-8').read()
found = re.search(r'(?ms)^## ' + re.escape(VERSION) + r'\s*\n(.*?)(?=^## |\Z)', log)
if not found:
    sys.exit('CHANGELOG.md says nothing about ' + VERSION)
notes = found.group(1).strip() + '\n\n---\n\n**Download `JumanjiRecomp.zip` below**, unzip it and start `JumanjiLauncher.exe`. ' \
    'No game files are included: you need an image of your own disc, Jumanji (Europe), SLES-54382.\n'

run('git', 'add', '-A')
print(run('git', 'diff', '--cached', '--shortstat') or 'no change in the sources')
if '--go' not in sys.argv:
    print('version', VERSION, 'is ready in', OUT, '(nothing published; --go does it)')
    sys.exit()

if run('git', 'status', '--porcelain'):
    run('git', 'commit', '-m', 'Version ' + VERSION)
run('git', 'push', '-u', 'origin', 'main')
file = os.path.join(ROOT, 'dist', 'notes.md')
open(file, 'w', encoding='utf-8', newline='\n').write(notes)
# (a draft first: the launchers see the release only when its file is complete)
run('gh', 'release', 'create', 'v' + VERSION, ZIP, '--repo', REPOSITORY, '--target', 'main', '--title', 'Jumanji PS2 Recomp ' + VERSION, '--notes-file', file, '--draft')
run('gh', 'release', 'edit', 'v' + VERSION, '--repo', REPOSITORY, '--draft=false', '--latest')
os.remove(file)
print(run('gh', 'release', 'view', 'v' + VERSION, '--repo', REPOSITORY, '--json', 'url,assets', '--jq', '.url, (.assets[] | .name + " " + (.size | tostring))'))
