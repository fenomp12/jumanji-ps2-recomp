#!/usr/bin/env bash
# Profile-guided build of the runtime (clang): pgo.sh gen | use
#   gen  builds an instrumented runtime and links build/native-<game>/ps2run_gen.exe; play with it (end it with --frames so it exits normally)
#        and the profile lands in build/pgo/*.profraw
#   use  merges the profiles and builds the runtime with them, linking build/native-<game>/ps2run_pgo.exe
# Only the runtime is trained: the game's own code runs different parts in every minigame, and code the training never reached would be laid out as cold.
set -e
cd "$(dirname "$0")/.."
root="$(pwd -W 2> /dev/null || pwd)"; game=${PS2_GAME:-jumanji}; prof="$root/build/pgo"
base="-mavx2 -ffp-contract=off"
case "$1" in
  gen) flags="$base -fprofile-generate=\"$prof\""; link="-fprofile-generate -Wl,--wrap=_Exit \"$prof/exit.o\"" ;;
  use) llvm-profdata merge -o "$prof/jumanji.profdata" "$prof"/*.profraw
       flags="$base -fprofile-use=\"$prof/jumanji.profdata\" -Wno-profile-instr-unprofiled -Wno-profile-instr-out-of-date -mllvm -pgso=false ${PS2_PGO_EXTRA:-}"; link="${PS2_PGO_LINK:-}" ;;
  *) echo "pgo.sh gen | use"; exit 2 ;;
esac
dir="build/runtime-pgo-$1"
mkdir -p "$prof"
# the runner ends with _Exit, which skips the profile's own exit handler
printf 'extern "C" { int __llvm_profile_write_file(void); [[noreturn]] void __real__Exit(int); [[noreturn]] void __wrap__Exit(int c) { __llvm_profile_write_file(); __real__Exit(c); } }\n' > "$prof/exit.cpp"
clang++ -O2 -c "$prof/exit.cpp" -o "$prof/exit.o"
cmake -S . -B "$dir" -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_CXX_COMPILER=clang++ -DPS2_NO_BAKED_CXX=ON -DCMAKE_CXX_FLAGS="$flags" > "$dir.cmake.log" 2>&1 || { tail -20 "$dir.cmake.log"; exit 1; }
[ "$1" = use ] && find "$dir" -name '*.obj' -newermt 1970-01-01 ! -newer "$prof/jumanji.profdata" -delete
ninja -C "$dir" ps2runtime > "$dir.ninja.log" 2>&1 || { grep -m20 "error" "$dir.ninja.log"; exit 1; }
# the game's link command with this runtime in the place of the usual one
native="build/native-$game"
line="$(ninja -C "$native" -t commands ps2run | tail -1 | tr '\\' '/')"
line="$(printf '%s' "$line" | grep -o '[^&]*-o ps2run\.exe[^&]*' | head -1)"
lib="$(printf '%s' "$line" | grep -oE '("[^"]*|[^ "]*)libps2runtime\.a"?' | head -1)"
[ -n "$lib" ] || { echo "no runtime library in the link command"; exit 1; }
line="${line//"$lib"/"\"$root/$dir/libps2runtime.a\""}"
line="${line/-o ps2run.exe/-o ps2run_$1.exe $link}"
line="$(printf '%s' "$line" | sed -E 's/-Wl,--out-implib,[^ ]+//')"
[ "$1" = use ] && line="${line/ps2run_use.exe/ps2run_pgo.exe}"
(cd "$native" && eval "$line")
echo "done: $native"
