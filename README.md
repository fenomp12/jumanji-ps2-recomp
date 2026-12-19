<p align="center"><img src="docs/images/banner.svg" alt="Jumanji PS2 Recomp" width="100%"></p>

<p align="center">
  <a href="https://github.com/fenomp12/jumanji-ps2-recomp/releases/latest"><img src="https://img.shields.io/github/v/release/fenomp12/jumanji-ps2-recomp?label=download&color=d6aa3e" alt="Latest release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-46804f" alt="Windows 10 and 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-MIT-46804f" alt="MIT licence"></a>
  <img src="https://img.shields.io/badge/game%20files-not%20included-b4472f" alt="Game files not included">
</p>

A native Windows PC port of **Jumanji** for the PlayStation 2 (PS2, Europe / PAL, **SLES-54382**), made by static recompilation (a "recomp"). The game's own code is
translated to C++ and compiled for your PC, so this is not a PS2 emulator with a game inside it, and it needs no BIOS.

> [!IMPORTANT]
> **No game files are included, here or in the downloads.** There is no disc image, no music, no pictures and no code from the game.
> You need your own copy of the game, and the launcher prepares it on your PC. Please don't ask for game files or links to them:
> such issues are closed.

## Play

1. Download **`JumanjiRecomp.zip`** from the [latest release](https://github.com/fenomp12/jumanji-ps2-recomp/releases/latest).
2. Unzip it into a normal folder, such as Documents or Games (not Program Files), and start `JumanjiLauncher.exe`.
3. Choose the image of your own disc: `.iso`, `.bin` with `.cue`, or a `.zip` with one of them.
4. Wait while the launcher prepares the game. This happens once and takes a few minutes at most on a recent PC.
5. Press **PLAY**.

The launcher is not signed, so Windows may warn about it. *More info*, then *Run anyway*, starts it.

| | Needed |
|---|---|
| System | Windows 10 or 11, 64-bit |
| Processor | with AVX2 (most since 2013) |
| Graphics | Vulkan or Direct3D 12 |
| Disk | about 1 GB free |
| Game | Jumanji (Europe), SLES-54382. Other versions are not supported |

## Features

- **Upscaling and anti-aliasing:** automatic, quality and performance modes, higher internal resolutions, FSR 1, FXAA, sharpening and screen filters
- **Frame rate:** 60 fps, or as high as your monitor and PC allow, up to 240. The added frames are for the picture: the game keeps its original speed
- **In-game menu (F1):** change the picture, sound, controls and keys while you play, by mouse, keyboard or controller
- **Up to 4 players** on one PC, with Xbox, PlayStation and other controllers, or the keyboard
- **Quick saves**, next to the game's own memory card saves
- **HD textures:** dump, edit and load your own
- **Updates:** the launcher tells you about a new version and installs it with one click

| Play | Graphics |
|---|---|
| ![The launcher's Play page](docs/images/play.png) | ![The launcher's Graphics page](docs/images/graphics.png) |

### Keys

| Key | What it does |
|---|---|
| F1 | Menu (on a controller: Select, then Start) |
| F2 | Picture style |
| F5 / F8 | Quick save / quick load |
| F11 | Full screen |

## Updates

When it starts, the launcher asks GitHub for the number of the newest release. If there is one, *Update now* downloads it, checks its SHA-256
checksum and replaces the old files. Your saves, options and prepared game stay. When the engine itself changed, the launcher then makes the game
again from the copy on your PC, so you don't choose the disc a second time.

Nothing is installed without your click, and the check can be turned off on the *System* page.

## How it works

```mermaid
flowchart LR
    A[Your disc image] --> B[Launcher checks it]
    B --> C[Recompiler: PS2 code to C++]
    C --> D[Bundled compiler]
    E[Engine: graphics, sound, input] --> D
    D --> F[Native game on your PC]
```

Everything in that chain runs on your own PC. The download holds the recompiler, a compiler and the engine, which stands in for the rest of the
console. The only things about the game in it are a checksum, to recognise the right version, and a list of positions and sizes
that says where in the program its parts are.

The engine is [ps2-native-recomp](https://github.com/exoteric33/ps2-native-recomp) with changes for this game:
[what was changed](docs/ENGINE_CHANGES.md).

## Good to know

- There is no online play. Up to 4 people can play on the same PC.
- The game was tested on a laptop with integrated Radeon graphics. Other graphics cards and monitors above 60 Hz have had little testing, so
  [reports](https://github.com/fenomp12/jumanji-ps2-recomp/issues) are welcome.
- Don't share the folder once a game is prepared in it: the `game` folder is made from your disc. Share the link to this page instead.

## Build it yourself

See [docs/BUILDING.md](docs/BUILDING.md). To play you don't need this: the release has everything.

## Credits

**Jumanji PS2 Recomp is made by [fenomp](https://github.com/fenomp12).**

Built on [ps2-native-recomp](https://github.com/exoteric33/ps2-native-recomp) by exoteric33, which is based on
[ps2-web-recomp](https://github.com/snuri00/ps2-web-recomp) by Samir Nuri. It also uses [wgpu-native](https://github.com/gfx-rs/wgpu-native),
[SDL 2](https://www.libsdl.org), the [DirectX Shader Compiler](https://github.com/microsoft/DirectXShaderCompiler) and
[LLVM-MinGW](https://github.com/mstorsjo/llvm-mingw). Their licences are in `app/licenses` in every release.

## Legal

The source code here is under the [MIT licence](LICENSE). The licence covers this project's code only, not the game.

This is a free, unofficial fan project. It is not affiliated with, endorsed by or connected to Sony, or the publisher, developers or
rights holders of Jumanji. *Jumanji*, *PlayStation* and all other names belong to their owners and are used only to say what the project works with.
It contains no material from the game. Use it only with a copy you own, and follow the law where you live.
