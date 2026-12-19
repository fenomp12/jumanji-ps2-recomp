#pragma once
#include <atomic>
#include <cstdint>

namespace ps2 {
// Display-only options, independent of emulated GS state and save states.
// bit 0: edge antialiasing.
// bit 2: sharp enlargement (cubic plus light contrast-adaptive sharpening), the other two bits are not used with it.
// bit 1: soft enlargement (a smooth blend everywhere) instead of the sharp one (hard pixels, only their borders blend).
void set_video_options(std::uint32_t options);
std::uint32_t video_options();
// The program's own working threads note themselves as they start; busiest_thread() is the share of the time (0 to 1) the busiest of them has
// worked since the last call, so what is left says how much faster the whole could go (0 before the second call, and where it cannot be told).
void note_thread();
double busiest_thread();
void set_video_scale(std::uint32_t scale);
std::uint32_t video_scale();

// Jumanji Recomp: the picture options of the launcher and the in-game settings. They start from the environment (PS2_UPSCALER and so on,
// see picture_options() in system.cpp) and may be changed at any time; the present pass reads them for every picture.
struct PictureOptions {
    std::atomic<std::uint32_t> upscaler{0};     // 0 auto (the F2 look), 1 nearest, 2 bilinear, 3 bicubic, 4 lanczos, 5 fsr
    std::atomic<std::uint32_t> aa{0};           // 0 off, 1 fxaa
    std::atomic<std::uint32_t> filter{0};       // 0 none, 1 scanlines, 2 crt
    std::atomic<std::uint32_t> sharpen{0};      // 0..100
    std::atomic<std::uint32_t> gamma{100};      // 50..300
    std::atomic<std::int32_t> brightness{0};    // -100..100
    std::atomic<std::uint32_t> contrast{100}, saturation{100};  // 0..200
    std::atomic<std::uint32_t> scanlines{35};   // 0..100
    std::atomic<std::uint32_t> aspect{0};       // 0 auto, 1 4:3, 2 16:9, 3 fill the window
    std::atomic<std::uint32_t> vsync{0};        // 0 mailbox, 1 fifo, 2 relaxed, 3 immediate
    std::atomic<bool> fast{false};              // the game runs above normal speed: presenting must never wait for the screen
};
PictureOptions &picture_options();
}
