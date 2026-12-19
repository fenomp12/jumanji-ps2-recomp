#include "quickmenu.hpp"

#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#endif

#include <algorithm>
#include <cmath>
#include <cstring>
#include <iterator>
#include <map>
#include <memory>
#include <utility>

namespace quickmenu {
namespace {

// The font: 5 x 8 pixels per letter, printable ASCII (32 to 126), drawn for this project (no font file, no licence to carry). One letter a
// line, its 8 rows from the top separated by spaces, '#' a lit pixel. Capitals and digits use rows 0 to 6; row 7 is for the tails of
// g, j, p, q, y and the comma.
constexpr const char *kFont[95] = {
    "..... ..... ..... ..... ..... ..... ..... .....",  // space
    "..#.. ..#.. ..#.. ..#.. ..#.. ..... ..#.. .....",  // !
    ".#.#. .#.#. ..... ..... ..... ..... ..... .....",  // "
    ".#.#. .#.#. ##### .#.#. ##### .#.#. .#.#. .....",  // #
    "..#.. .#### #.#.. .###. ..#.# ####. ..#.. .....",  // $
    "##... ##..# ...#. ..#.. .#... #..## ...## .....",  // %
    ".##.. #..#. #.#.. .#... #.#.# #..#. .##.# .....",  // &
    "..#.. ..#.. ..... ..... ..... ..... ..... .....",  // '
    "...#. ..#.. .#... .#... .#... ..#.. ...#. .....",  // (
    ".#... ..#.. ...#. ...#. ...#. ..#.. .#... .....",  // )
    "..... ..#.. #.#.# .###. #.#.# ..#.. ..... .....",  // *
    "..... ..#.. ..#.. ##### ..#.. ..#.. ..... .....",  // +
    "..... ..... ..... ..... ..... .##.. ..#.. .#...",  // ,
    "..... ..... ..... ##### ..... ..... ..... .....",  // -
    "..... ..... ..... ..... ..... .##.. .##.. .....",  // .
    "..... ....# ...#. ..#.. .#... #.... ..... .....",  // /
    ".###. #...# #..## #.#.# ##..# #...# .###. .....",  // 0
    "..#.. .##.. ..#.. ..#.. ..#.. ..#.. .###. .....",  // 1
    ".###. #...# ....# ...#. ..#.. .#... ##### .....",  // 2
    "##### ...#. ..#.. ...#. ....# #...# .###. .....",  // 3
    "...#. ..##. .#.#. #..#. ##### ...#. ...#. .....",  // 4
    "##### #.... ####. ....# ....# #...# .###. .....",  // 5
    "..##. .#... #.... ####. #...# #...# .###. .....",  // 6
    "##### ....# ...#. ..#.. .#... .#... .#... .....",  // 7
    ".###. #...# #...# .###. #...# #...# .###. .....",  // 8
    ".###. #...# #...# .#### ....# ...#. .##.. .....",  // 9
    "..... .##.. .##.. ..... .##.. .##.. ..... .....",  // :
    "..... .##.. .##.. ..... .##.. ..#.. .#... .....",  // ;
    "...#. ..#.. .#... #.... .#... ..#.. ...#. .....",  // <
    "..... ..... ##### ..... ##### ..... ..... .....",  // =
    ".#... ..#.. ...#. ....# ...#. ..#.. .#... .....",  // >
    ".###. #...# ....# ...#. ..#.. ..... ..#.. .....",  // ?
    ".###. #...# ....# .##.# #.#.# #.#.# .###. .....",  // @
    ".###. #...# #...# ##### #...# #...# #...# .....",  // A
    "####. #...# #...# ####. #...# #...# ####. .....",  // B
    ".###. #...# #.... #.... #.... #...# .###. .....",  // C
    "####. #...# #...# #...# #...# #...# ####. .....",  // D
    "##### #.... #.... ####. #.... #.... ##### .....",  // E
    "##### #.... #.... ####. #.... #.... #.... .....",  // F
    ".###. #...# #.... #.### #...# #...# .#### .....",  // G
    "#...# #...# #...# ##### #...# #...# #...# .....",  // H
    ".###. ..#.. ..#.. ..#.. ..#.. ..#.. .###. .....",  // I
    "..### ...#. ...#. ...#. ...#. #..#. .##.. .....",  // J
    "#...# #..#. #.#.. ##... #.#.. #..#. #...# .....",  // K
    "#.... #.... #.... #.... #.... #.... ##### .....",  // L
    "#...# ##.## #.#.# #.#.# #...# #...# #...# .....",  // M
    "#...# #...# ##..# #.#.# #..## #...# #...# .....",  // N
    ".###. #...# #...# #...# #...# #...# .###. .....",  // O
    "####. #...# #...# ####. #.... #.... #.... .....",  // P
    ".###. #...# #...# #...# #.#.# #..#. .##.# .....",  // Q
    "####. #...# #...# ####. #.#.. #..#. #...# .....",  // R
    ".#### #.... #.... .###. ....# ....# ####. .....",  // S
    "##### ..#.. ..#.. ..#.. ..#.. ..#.. ..#.. .....",  // T
    "#...# #...# #...# #...# #...# #...# .###. .....",  // U
    "#...# #...# #...# #...# #...# .#.#. ..#.. .....",  // V
    "#...# #...# #...# #.#.# #.#.# #.#.# .#.#. .....",  // W
    "#...# #...# .#.#. ..#.. .#.#. #...# #...# .....",  // X
    "#...# #...# .#.#. ..#.. ..#.. ..#.. ..#.. .....",  // Y
    "##### ....# ...#. ..#.. .#... #.... ##### .....",  // Z
    ".###. .#... .#... .#... .#... .#... .###. .....",  // [
    "..... #.... .#... ..#.. ...#. ....# ..... .....",  // backslash
    ".###. ...#. ...#. ...#. ...#. ...#. .###. .....",  // ]
    "..#.. .#.#. #...# ..... ..... ..... ..... .....",  // ^
    "..... ..... ..... ..... ..... ..... ##### .....",  // _
    ".#... ..#.. ..... ..... ..... ..... ..... .....",  // `
    "..... ..... .###. ....# .#### #...# .#### .....",  // a
    "#.... #.... #.##. ##..# #...# #...# ####. .....",  // b
    "..... ..... .###. #.... #.... #...# .###. .....",  // c
    "....# ....# .##.# #..## #...# #...# .#### .....",  // d
    "..... ..... .###. #...# ##### #.... .###. .....",  // e
    "..##. .#..# .#... ###.. .#... .#... .#... .....",  // f
    "..... ..... .#### #...# #...# .#### ....# .###.",  // g
    "#.... #.... #.##. ##..# #...# #...# #...# .....",  // h
    "..#.. ..... .##.. ..#.. ..#.. ..#.. .###. .....",  // i
    "...#. ..... ..##. ...#. ...#. ...#. #..#. .##..",  // j
    "#.... #.... #..#. #.#.. ##... #.#.. #..#. .....",  // k
    ".##.. ..#.. ..#.. ..#.. ..#.. ..#.. .###. .....",  // l
    "..... ..... ##.#. #.#.# #.#.# #.#.# #.#.# .....",  // m
    "..... ..... #.##. ##..# #...# #...# #...# .....",  // n
    "..... ..... .###. #...# #...# #...# .###. .....",  // o
    "..... ..... ####. #...# #...# ####. #.... #....",  // p
    "..... ..... .#### #...# #...# .#### ....# ....#",  // q
    "..... ..... #.##. ##..# #.... #.... #.... .....",  // r
    "..... ..... .###. #.... .###. ....# ####. .....",  // s
    ".#... .#... ###.. .#... .#... .#..# ..##. .....",  // t
    "..... ..... #...# #...# #...# #..## .##.# .....",  // u
    "..... ..... #...# #...# #...# .#.#. ..#.. .....",  // v
    "..... ..... #...# #...# #.#.# #.#.# .#.#. .....",  // w
    "..... ..... #...# .#.#. ..#.. .#.#. #...# .....",  // x
    "..... ..... #...# #...# #...# .#### ....# .###.",  // y
    "..... ..... ##### ...#. ..#.. .#... ##### .....",  // z
    "...#. ..#.. ..#.. .#... ..#.. ..#.. ...#. .....",  // {
    "..#.. ..#.. ..#.. ..#.. ..#.. ..#.. ..#.. .....",  // |
    ".#... ..#.. ..#.. ...#. ..#.. ..#.. .#... .....",  // }
    "..... ..... .#... #.#.# ...#. ..... ..... .....",  // ~
};

enum class Does { resume, tab, keys, save, load, quit };
struct Item {
    const char *name;
    Does does;
    int tab;
    const char *key, *about;
};
constexpr Item kItems[] = {
    {"Resume", Does::resume, -1, "F1", "Back to the game."},
    {"Picture", Does::tab, 0, "", ""},
    {"Colour", Does::tab, 1, "", ""},
    {"Display", Does::tab, 2, "", ""},
    {"Sound", Does::tab, 3, "", ""},
    {"Controllers", Does::tab, 4, "", ""},
    {"Speed", Does::tab, 5, "", ""},
    {"Key bindings", Does::keys, -1, "", ""},
    {"Quick save", Does::save, -1, "F5", "Saves the whole game exactly as it is now."},
    {"Quick load", Does::load, -1, "F8", "Goes back to the last quick save."},
    {"Quit game", Does::quit, -1, "", "Writes the memory card and closes the game."},
};
constexpr int kItemCount = static_cast<int>(std::size(kItems));
constexpr int kKeysItem = 7;

struct Color {
    float r, g, b, a;
};
constexpr Color rgb(int hex, float a = 1.0f) { return {((hex >> 16) & 255) / 255.0f, ((hex >> 8) & 255) / 255.0f, (hex & 255) / 255.0f, a}; }
constexpr Color kDimmer = rgb(0x04070a, 0.55f), kPanel = rgb(0x10161b, 0.97f), kList = rgb(0x0a0f13, 1.0f), kRow = rgb(0x1b242b), kRowLit = rgb(0x26323b),
                kAccent = rgb(0xf5b83d), kOnAccent = rgb(0x1a1204), kText = rgb(0xeef2f5), kSoft = rgb(0x93a1ab), kTrack = rgb(0x3a4852), kEdge = rgb(0xffffff, 0.08f);

// A letter as coverage (0..255), made once per size.
struct Glyph {
    int width = 0, height = 0, left = 0, advance = 0;
    std::vector<std::uint8_t> cover;
};
struct Font {
    int ascent = 0, height = 0;
    Glyph glyphs[95];
};

const Font &font(int pixels, bool bold) {
    static std::map<std::pair<int, bool>, std::unique_ptr<Font>> made;
    std::unique_ptr<Font> &slot = made[{pixels, bold}];
    if (slot) return *slot;
    slot = std::make_unique<Font>();
    Font &f = *slot;
#ifdef _WIN32
    const HDC dc = CreateCompatibleDC(nullptr);
    const HFONT face = CreateFontW(-pixels, 0, 0, 0, bold ? FW_SEMIBOLD : FW_NORMAL, 0, 0, 0, DEFAULT_CHARSET, OUT_TT_PRECIS, CLIP_DEFAULT_PRECIS, ANTIALIASED_QUALITY,
                                   DEFAULT_PITCH | FF_SWISS, L"Segoe UI");
    const int side = pixels * 2 + 8, pad = pixels / 4 + 1;
    BITMAPINFO info{};
    info.bmiHeader.biSize = sizeof info.bmiHeader;
    info.bmiHeader.biWidth = side;
    info.bmiHeader.biHeight = -side;
    info.bmiHeader.biPlanes = 1;
    info.bmiHeader.biBitCount = 32;
    void *bits = nullptr;
    const HBITMAP bitmap = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &bits, nullptr, 0);
    if (dc && face && bitmap && bits) {
        const HGDIOBJ old_bitmap = SelectObject(dc, bitmap), old_face = SelectObject(dc, face);
        SetTextColor(dc, RGB(255, 255, 255));
        SetBkMode(dc, TRANSPARENT);
        TEXTMETRICW metrics{};
        GetTextMetricsW(dc, &metrics);
        f.ascent = metrics.tmAscent;
        f.height = metrics.tmHeight;
        for (int i = 0; i < 95; ++i) {
            const wchar_t c = static_cast<wchar_t>(32 + i);
            std::memset(bits, 0, static_cast<std::size_t>(side) * side * 4);
            TextOutW(dc, pad, 0, &c, 1);
            GdiFlush();
            SIZE size{};
            GetTextExtentPoint32W(dc, &c, 1, &size);
            Glyph &g = f.glyphs[i];
            g.advance = size.cx;
            g.left = -pad;
            g.width = std::min<int>(side, size.cx + 2 * pad);
            g.height = std::min<int>(side, f.height);
            g.cover.resize(static_cast<std::size_t>(g.width) * g.height);
            for (int y = 0; y < g.height; ++y)
                for (int x = 0; x < g.width; ++x) g.cover[y * g.width + x] = static_cast<const std::uint8_t *>(bits)[(y * side + x) * 4 + 1];
        }
        SelectObject(dc, old_bitmap);
        SelectObject(dc, old_face);
    }
    if (bitmap) DeleteObject(bitmap);
    if (face) DeleteObject(face);
    if (dc) DeleteDC(dc);
    if (f.height) return f;
#endif
    // the built-in font, as big as fits
    const int s = std::max(1, pixels / 9);
    f.height = 10 * s;
    f.ascent = 8 * s;
    for (int i = 0; i < 95; ++i) {
        Glyph &g = f.glyphs[i];
        g.advance = 6 * s;
        g.width = 5 * s;
        g.height = 9 * s;
        g.cover.assign(static_cast<std::size_t>(g.width) * g.height, 0);
        for (int y = 0; y < 8 * s; ++y)
            for (int x = 0; x < g.width; ++x) g.cover[(y + s) * g.width + x] = kFont[i][y / s * 6 + x / s] == '#' ? 255 : 0;
    }
    return f;
}

struct Canvas {
    Picture &p;
    void blend(int x, int y, const Color &c, float cover) {
        std::uint32_t &d = p.rgba[static_cast<std::size_t>(y) * p.width + x];
        const float sa = c.a * cover;
        if (sa >= 0.999f) {
            d = pack(c.r, c.g, c.b, 1.0f);
            return;
        }
        const float da = static_cast<float>(d >> 24) / 255.0f, keep = da * (1.0f - sa), a = sa + keep;
        if (a <= 0.0f) return;
        const auto mix = [&](float s, int shift) { return (s * sa + static_cast<float>((d >> shift) & 255u) / 255.0f * keep) / a; };
        d = pack(mix(c.r, 0), mix(c.g, 8), mix(c.b, 16), a);
    }
    static std::uint32_t pack(float r, float g, float b, float a) {
        const auto byte = [](float v) { return static_cast<std::uint32_t>(std::clamp(v, 0.0f, 1.0f) * 255.0f + 0.5f); };
        return byte(r) | byte(g) << 8 | byte(b) << 16 | byte(a) << 24;
    }
    // a rectangle with round corners and smooth edges; `border` > 0 draws only its outline
    void box(float x, float y, float w, float h, float radius, const Color &c, float border = 0.0f) {
        radius = std::min(radius, std::min(w, h) / 2.0f);
        const int x0 = std::max(0, static_cast<int>(std::floor(x))), y0 = std::max(0, static_cast<int>(std::floor(y)));
        const int x1 = std::min(p.width, static_cast<int>(std::ceil(x + w))), y1 = std::min(p.height, static_cast<int>(std::ceil(y + h)));
        const float cx = x + w / 2.0f, cy = y + h / 2.0f, hx = w / 2.0f - radius, hy = h / 2.0f - radius;
        for (int j = y0; j < y1; ++j)
            for (int i = x0; i < x1; ++i) {
                const float qx = std::fabs(static_cast<float>(i) + 0.5f - cx) - hx, qy = std::fabs(static_cast<float>(j) + 0.5f - cy) - hy;
                const float ox = std::max(qx, 0.0f), oy = std::max(qy, 0.0f);
                const float edge = (ox > 0.0f && oy > 0.0f ? std::sqrt(ox * ox + oy * oy) : std::max(ox, oy)) + std::min(std::max(qx, qy), 0.0f) - radius;
                float cover = std::clamp(0.5f - edge, 0.0f, 1.0f);
                if (border > 0.0f) cover *= std::clamp(edge + border + 0.5f, 0.0f, 1.0f);
                if (cover > 0.0f) blend(i, j, c, cover);
            }
    }
    // an arrow head of half height r that points left (-1) or right (1)
    void arrow(float cx, float cy, float r, int way, float thick, const Color &c) {
        for (int j = std::max(0, static_cast<int>(cy - r - 2)); j < std::min(p.height, static_cast<int>(cy + r + 3)); ++j)
            for (int i = std::max(0, static_cast<int>(cx - r - 2)); i < std::min(p.width, static_cast<int>(cx + r + 3)); ++i) {
                const float dy = std::fabs(static_cast<float>(j) + 0.5f - cy), dx = (static_cast<float>(i) + 0.5f - cx) * static_cast<float>(way) - r / 2.0f;
                // the line from the tip (0, 0) to (-r, r), seen from either side
                const float t = std::clamp((-dx + dy) / 2.0f, 0.0f, r), ex = dx + t, ey = dy - t;
                const float cover = std::clamp(thick / 2.0f + 0.5f - std::sqrt(ex * ex + ey * ey), 0.0f, 1.0f);
                if (cover > 0.0f) blend(i, j, c, cover);
            }
    }
    static int width(const Font &f, const std::string &line) {
        int w = 0;
        for (unsigned char ch : line) w += f.glyphs[(ch >= 32 && ch <= 126 ? ch : '?') - 32].advance;
        return w;
    }
    // `middle` is the height the capitals are centred on
    void text(const Font &f, float x, float middle, const std::string &line, const Color &c) {
        int at = static_cast<int>(std::lround(x));
        const int top = static_cast<int>(std::lround(middle)) - f.ascent + static_cast<int>(static_cast<float>(f.ascent) * 0.33f);
        for (unsigned char ch : line) {
            const Glyph &g = f.glyphs[(ch >= 32 && ch <= 126 ? ch : '?') - 32];
            for (int j = 0; j < g.height; ++j) {
                const int y = top + j;
                if (y < 0 || y >= p.height) continue;
                for (int i = 0; i < g.width; ++i) {
                    const int px = at + g.left + i;
                    const std::uint8_t v = g.cover[static_cast<std::size_t>(j) * g.width + i];
                    if (v && px >= 0 && px < p.width) blend(px, y, c, static_cast<float>(v) / 255.0f);
                }
            }
            at += g.advance;
        }
    }
};

std::string fitted(const Font &f, std::string t, int room) {
    if (Canvas::width(f, t) <= room) return t;
    while (!t.empty() && Canvas::width(f, t + "...") > room) t.pop_back();
    return t + "...";
}

}  // namespace

int Menu::tab() const { return kItems[item_].tab; }
bool Menu::on_keys_page() const { return item_ == kKeysItem; }

void Menu::open() {
    *this = Menu();  // always starts on Resume, so a second press of the key that opened it gives the game back
    open_ = true;
}

void Menu::set_rows(int count) {
    rows_ = count;
    row_ = std::clamp(row_, 0, std::max(0, lines() - 1));
}

void Menu::select(int item) {
    if (item == item_) return;
    item_ = item;
    row_ = top_ = 0;
    armed_ = false;
}

void Menu::fit() {
    if (shown_ <= 0) return;
    if (row_ < top_) top_ = row_;
    if (row_ >= top_ + shown_) top_ = row_ - shown_ + 1;
    top_ = std::clamp(top_, 0, std::max(0, lines() - shown_));
}

void Menu::move(int delta) {
    armed_ = false;
    if (in_page_ && lines() > 0) row_ = (row_ + delta % lines() + lines()) % lines();
    else select((item_ + delta % kItemCount + kItemCount) % kItemCount);
}

void Menu::page(int delta) {
    int now = tab() >= 0 ? tab() + delta : delta > 0 ? 0 : kTabs - 1;
    now = (now + kTabs) % kTabs;
    for (int i = 0; i < kItemCount; ++i)
        if (kItems[i].tab == now) {
            select(i);
            break;
        }
    in_page_ = true;
}

bool Menu::back() {
    capturing_ = armed_ = false;
    if (!in_page_) return false;
    in_page_ = false;
    return true;
}

Command Menu::choose() {
    if (in_page_) {
        if (!on_keys_page()) return Command::setting;
        if (row_ < rows_) {
            armed_ = false;
            capturing_ = true;
            return Command::key_edit;
        }
        armed_ = !armed_;  // asks once
        return armed_ ? Command::none : Command::key_defaults;
    }
    switch (kItems[item_].does) {
    case Does::resume: return Command::resume;
    case Does::save: return Command::save;
    case Does::load: return Command::load;
    case Does::quit:
        if (armed_) return Command::quit;
        armed_ = true;  // asks once
        return Command::none;
    default: in_page_ = true; row_ = top_ = 0; return Command::none;
    }
}

Command Menu::side(int step) {
    if (in_page_) {
        if (tab() >= 0) return Command::setting;
        if (step < 0) back();
    } else if (step > 0 && (tab() >= 0 || on_keys_page())) {
        in_page_ = true;
    }
    return Command::none;
}

const Menu::Hit *Menu::find(int x, int y) const {
    for (auto h = hits_.rbegin(); h != hits_.rend(); ++h)
        if (h->in(x, y)) return &*h;
    return nullptr;
}

bool Menu::hover(int x, int y) {
    if (capturing_) return false;
    const Hit *h = find(x, y);
    const int over = h && h->what == Hit::list ? h->index : -1;
    bool changed = over != hover_;
    hover_ = over;
    if (h && h->what != Hit::list && (!in_page_ || row_ != h->index)) {
        in_page_ = true;
        row_ = h->index;
        armed_ = false;
        changed = true;
    }
    return changed;
}

Command Menu::press(int x, int y, int &step) {
    const Hit *found = find(x, y);
    step = 1;
    if (!found) return Command::none;
    const Hit h = *found;
    if (h.what == Hit::list) {
        const bool action = kItems[h.index].tab < 0 && h.index != kKeysItem;
        select(h.index);
        in_page_ = false;
        return action ? choose() : Command::none;
    }
    in_page_ = true;
    row_ = h.index;
    if (h.what == Hit::less) step = -1;
    if (h.what == Hit::slider) {
        drag_ = true;
        return drag(x);
    }
    return choose();
}

Command Menu::drag(int x) {
    for (const Hit &h : hits_)
        if (h.what == Hit::slider && h.index == row_) {
            const double ends = h.h / 2.0;  // the area reaches half a knob past both ends of the track
            slide_ = std::clamp((x - h.x - ends) / std::max(1.0, h.w - 2.0 * ends), 0.0, 1.0);
            return Command::slide;
        }
    return Command::none;
}

void Menu::draw(int window_width, int window_height, const Values &values, Picture &out) {
    if (tab() >= 0 || on_keys_page()) set_rows(static_cast<int>(values.rows.size()));
    else set_rows(0);
    out.width = window_width;
    out.height = window_height;
    out.x = out.y = 0;
    out.rgba.assign(static_cast<std::size_t>(out.width) * out.height, Canvas::pack(kDimmer.r, kDimmer.g, kDimmer.b, kDimmer.a));
    hits_.clear();
    Canvas c{out};
    // everything below is in units of a 1080 x 720 window
    const float u = std::clamp(std::min(static_cast<float>(window_width) / 1040.0f, static_cast<float>(window_height) / 660.0f), 0.5f, 4.0f);
    const auto px = [u](float v) { return static_cast<int>(std::lround(v * u)); };
    const Font &big = font(px(26), true), &normal = font(px(17), false), &strong = font(px(17), true), &small = font(px(14), false);
    const float w = 1000 * u, h = 620 * u, x = (static_cast<float>(window_width) - w) / 2, y = (static_cast<float>(window_height) - h) / 2, list_w = 232 * u;
    for (int i = 6; i > 0; --i) c.box(x - i * 2 * u, y - i * 2 * u + 4 * u, w + i * 4 * u, h + i * 4 * u, (18 + 2 * i) * u, rgb(0x000000, 0.05f));  // a soft shadow
    c.box(x, y, w, h, 18 * u, kPanel);
    c.box(x, y, list_w, h, 18 * u, kList);
    c.box(x + list_w - 18 * u, y, 18 * u, h, 0, kList);
    c.box(x, y, w, h, 18 * u, kEdge, std::max(1.0f, u));
    c.text(big, x + 24 * u, y + 40 * u, "JUMANJI", kAccent);

    float at = y + 76 * u;
    for (int i = 0; i < kItemCount; ++i) {
        if (i == 1 || i == 8) {  // a line between the groups
            c.box(x + 24 * u, at + 7 * u, list_w - 48 * u, std::max(1.0f, u), 0, kEdge);
            at += 15 * u;
        }
        const float row_h = 42 * u, bx = x + 12 * u, bw = list_w - 24 * u;
        const bool on = i == item_, lit = on && !in_page_;
        if (lit) c.box(bx, at, bw, row_h, 10 * u, kAccent);
        else if (on || i == hover_) c.box(bx, at, bw, row_h, 10 * u, on ? kRowLit : kRow);
        if (on && in_page_) c.box(bx, at + 11 * u, 4 * u, row_h - 22 * u, 2 * u, kAccent);
        const bool ask = kItems[i].does == Does::quit && armed_ && !in_page_;
        c.text(on ? strong : normal, bx + 16 * u, at + row_h / 2, ask ? "Press again to quit" : kItems[i].name, lit ? kOnAccent : on ? kText : kSoft);
        const std::string key = ask ? "" : kItems[i].key;
        c.text(small, bx + bw - 14 * u - Canvas::width(small, key), at + row_h / 2, key, lit ? kOnAccent : kSoft);
        hits_.push_back({static_cast<int>(bx), static_cast<int>(at), static_cast<int>(bw), static_cast<int>(row_h) + 1, Hit::list, i});
        at += 44 * u;
    }

    const float cx = x + list_w + 28 * u, cw = w - list_w - 56 * u;
    const bool keys = on_keys_page();
    c.text(big, cx, y + 40 * u, kItems[item_].name, kText);
    c.text(normal, cx + cw - Canvas::width(normal, values.status), y + 40 * u, values.status, kSoft);
    const float top = y + 76 * u, row_h = (keys ? 36 : 50) * u, gap = (keys ? 4 : 6) * u;
    const int room = static_cast<int>((h - 76 * u - 84 * u) / (row_h + gap));
    shown_ = std::min(lines(), room);
    fit();
    if (tab() < 0 && !keys) c.text(normal, cx, top + 12 * u, kItems[item_].about, kSoft);
    for (int r = 0; r < shown_; ++r) {
        const int index = top_ + r;
        const float ry = top + static_cast<float>(r) * (row_h + gap), mid = ry + row_h / 2, right = cx + cw - 16 * u;
        const bool lit = in_page_ && index == row_;
        c.box(cx, ry, cw, row_h, 10 * u, lit ? kRowLit : kRow);
        if (lit) c.box(cx, ry, cw, row_h, 10 * u, kAccent, 1.6f * u);
        hits_.push_back({static_cast<int>(cx), static_cast<int>(ry), static_cast<int>(cw), static_cast<int>(row_h), Hit::line, index});
        if (index >= rows_) {
            c.text(normal, cx + 16 * u, mid, lit && armed_ ? "Press again to put back the default keys" : "Put back the default keys", lit ? kText : kSoft);
            continue;
        }
        const Values::Row &row = values.rows[static_cast<std::size_t>(index)];
        c.text(normal, cx + 16 * u, mid, row.label, kText);
        if (keys) {
            const bool waits = lit && capturing_;
            const std::string t = waits ? "Press a key or a mouse button" : fitted(normal, row.value, px(400));
            c.text(normal, right - Canvas::width(normal, t), mid, t, waits ? kAccent : kSoft);
        } else if (row.kind == Kind::toggle) {
            const float tw = 46 * u, th = 24 * u;
            const bool on = row.fraction > 0.5;
            c.box(right - tw, mid - th / 2, tw, th, th / 2, on ? kAccent : kTrack);
            c.box(on ? right - th + 3 * u : right - tw + 3 * u, mid - th / 2 + 3 * u, th - 6 * u, th - 6 * u, th, on ? kOnAccent : kText);
        } else if (row.kind == Kind::slider) {
            const float value_w = 64 * u, track = 240 * u, tx = right - value_w - track, fill = track * static_cast<float>(std::clamp(row.fraction, 0.0, 1.0));
            c.box(tx, mid - 3 * u, track, 6 * u, 3 * u, kTrack);
            if (fill > 0) c.box(tx, mid - 3 * u, fill, 6 * u, 3 * u, kAccent);
            c.box(tx + fill - 9 * u, mid - 9 * u, 18 * u, 18 * u, 9 * u, lit ? kAccent : kText);
            c.text(normal, right - Canvas::width(normal, row.value), mid, row.value, kText);
            const int half = static_cast<int>(row_h / 2);
            hits_.push_back({static_cast<int>(tx) - half, static_cast<int>(mid) - half, static_cast<int>(track) + 2 * half, 2 * half, Hit::slider, index});
        } else {
            const float bw = 270 * u, bx = right - bw, side = 34 * u;
            c.box(bx, mid - side / 2, bw, side, 8 * u, lit ? rgb(0x141c22) : rgb(0x131a1f));
            c.arrow(bx + side / 2, mid, 5 * u, -1, 2 * u, lit ? kAccent : kSoft);
            c.arrow(bx + bw - side / 2, mid, 5 * u, 1, 2 * u, lit ? kAccent : kSoft);
            const std::string t = fitted(normal, row.value, static_cast<int>(bw - 2 * side));
            c.text(normal, bx + (bw - static_cast<float>(Canvas::width(normal, t))) / 2, mid, t, kText);
            hits_.push_back({static_cast<int>(bx), static_cast<int>(ry), static_cast<int>(bw / 2), static_cast<int>(row_h), Hit::less, index});
            hits_.push_back({static_cast<int>(bx + bw / 2), static_cast<int>(ry), static_cast<int>(bw / 2), static_cast<int>(row_h), Hit::more, index});
        }
    }
    if (lines() > shown_) {  // where the page is scrolled to
        const float all = static_cast<float>(shown_) * (row_h + gap) - gap, part = all * static_cast<float>(shown_) / static_cast<float>(lines());
        c.box(cx + cw + 10 * u, top, 4 * u, all, 2 * u, kRow);
        c.box(cx + cw + 10 * u, top + (all - part) * static_cast<float>(top_) / static_cast<float>(std::max(1, lines() - shown_)), 4 * u, part, 2 * u, kTrack);
    }

    std::string note = keys ? values.key_note : in_page_ && row_ < rows_ ? values.rows[static_cast<std::size_t>(row_)].note : "";
    c.text(small, cx, y + h - 58 * u, fitted(small, note, static_cast<int>(cw)), kAccent);
    const char *ok = values.playstation ? "Cross" : "A", *no = values.playstation ? "Circle" : "B", *pages = values.playstation ? "L1 / R1" : "LB / RB";
    std::string hint;
    if (capturing_) hint = values.controller ? "Any button  Cancel" : "Esc  Cancel";
    else if (values.controller) hint = in_page_ ? std::string(keys ? ok : "Left / Right") + "  Change      " + no + "  Back      " + pages + "  Page" : std::string(ok) + "  Select      " + no + "  Resume      " + pages + "  Page";
    else hint = in_page_ ? std::string(keys ? "Enter / Click" : "Left / Right / Click") + "  Change      Esc  Back      Page Up / Down  Page" : "Enter / Click  Select      Esc  Resume      Page Up / Down  Page";
    c.text(small, cx, y + h - 30 * u, hint, kSoft);
    c.text(small, cx + cw - Canvas::width(small, "Made by fenomp"), y + h - 30 * u, "Made by fenomp", kAccent);
}

void Menu::draw_note(int window_width, int window_height, const std::string &text, Picture &out, bool corner) {
    const float u = std::clamp(std::min(static_cast<float>(window_width) / 1040.0f, static_cast<float>(window_height) / 660.0f), 0.5f, 4.0f);
    const Font &f = font(static_cast<int>(std::lround((corner ? 15 : 18) * u)), true);
    const float pad = (corner ? 10 : 18) * u, h = (corner ? 28 : 42) * u;
    out.width = std::min(window_width, Canvas::width(f, text) + static_cast<int>(2 * pad));
    out.height = std::min(window_height, static_cast<int>(h));
    out.x = corner ? static_cast<int>(10 * u) : std::max(0, (window_width - out.width) / 2);
    out.y = corner ? static_cast<int>(10 * u) : window_height / 20;
    out.rgba.assign(static_cast<std::size_t>(out.width) * out.height, 0);
    Canvas c{out};
    c.box(0, 0, static_cast<float>(out.width), static_cast<float>(out.height), (corner ? 8 : 21) * u, rgb(0x10161b, corner ? 0.7f : 0.94f));
    c.text(f, pad, static_cast<float>(out.height) / 2, text, corner ? kAccent : kText);
}

}  // namespace quickmenu
