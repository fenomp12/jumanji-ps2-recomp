# Changes to the engine

`tools/ps2-native-recomp` is a copy of [ps2-native-recomp](https://github.com/exoteric33/ps2-native-recomp) at commit
`041bc897304148e6a39578b00655781008d6cdef` (MIT licence), with these changes:

- **Texture uploads** (`runtime/src/gs/gif.cpp`, `runtime/src/vif.cpp`): the game uses the interleaved mode of GIF path 3 (`GIF_MODE.IMT`). A texture
  transfer released by the mask now lands at the next `FLUSHA`, not at once, so it no longer overwrites a texture that is still being drawn with.
  This fixed wrong textures in several minigames.
- **Upscaling** (`runtime/src/gs/gpu`): quality modes that set the internal resolution by the window, and a rewritten FSR 1 pass.
- **Speed:** tile drawing on its own thread, smaller vertices, draws that would be painted over are dropped, work rings sized by the processor's
  cache, and a build tuned with profiles (`scripts/pgo.sh`).
- **Frame rate** (`host/window.cpp`): the rate of added frames adapts to what the PC can hold and recovers quickly.
- **In-game menu** (`host/quickmenu.cpp`): new look, mouse and controller support, and more settings.

Files of the original project that this port doesn't use are kept as they were.
