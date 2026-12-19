#pragma once

#include <cstdint>
#include <cstring>

namespace ps2 {

// What the game's controller port gets: the pad state of one port as the host tells it (system.cpp, latch_pads).
struct PadSample {
    std::uint16_t buttons = 0;
    std::uint8_t axes[4] = {0x80, 0x80, 0x80, 0x80};  // right x, right y, left x, left y (as set_pad_axis numbers them)
    std::uint8_t l2 = 0xFF, r2 = 0xFF;                // pressure of L2 and R2
    bool connected = false;
    bool operator==(const PadSample &o) const {
        return buttons == o.buttons && std::memcmp(axes, o.axes, 4) == 0 && l2 == o.l2 && r2 == o.r2 && connected == o.connected;
    }
};

}
