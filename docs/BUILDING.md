# Building

You need your own image of Jumanji (Europe), SLES-54382. Windows with Git Bash, [LLVM-MinGW](https://github.com/mstorsjo/llvm-mingw) (UCRT),
CMake, Ninja and Python 3.12 on `PATH`.

Run from `tools/ps2-native-recomp` in Git Bash:

```bash
# 1. libraries, then the game from your disc
bash scripts/setup.sh --native-only
bash scripts/port.sh jumanji "/path/to/your/Jumanji.bin" --native-only

# 2. the tuned engine: an instrumented build, a while of playing with it, then the final one
bash scripts/pgo.sh gen
build/native-jumanji/ps2run_gen.exe --window --disc games/jumanji/disc.iso --game-dir games/jumanji --frames 6000
bash scripts/pgo.sh use
```

Then from the top folder:

```bash
cmd //c "launcher\build.cmd"           # JumanjiLauncher.exe, with the C# compiler that Windows has
python launcher/make_release.py        # dist/JumanjiRecomp.zip
```

`make_release.py` stops if a file from the game would end up in the zip.

## A new version (for the maintainer)

1. Set the number in `launcher/Updater.cs` (`Current`) and describe it in `CHANGELOG.md` under the same number.
2. Build the launcher and the zip as above.
3. `python launcher/publish.py` shows what would be published; with `--go` it pushes the sources and makes the release.

The launcher compares its own number with the newest release's tag (`v1.2.3`) and downloads the file called `JumanjiRecomp.zip` from it.
