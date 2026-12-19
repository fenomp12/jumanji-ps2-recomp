#pragma once

// The in-game menu (F1, or Select then Start / Guide on a controller), drawn over the game picture in the window while the game waits: a
// list of pages and actions on the left, the page's settings on the right. This file only knows the highlight, where things are and how
// they look; host/window.cpp opens it, holds the game, feeds it keys, buttons and the pointer, and does what is asked for. The picture is
// made here on the CPU (text with Windows' own Segoe UI, a small built-in font elsewhere), and the window lays it over the game's picture:
// the WebGPU present pass (runtime/src/gs/gpu/overlay.hpp) or the SDL renderer. The game, its saved pictures and its save states never see it.

#include <cstdint>
#include <string>
#include <vector>

namespace quickmenu {

enum class Command {
    none, resume, save, load, look, fullscreen, keys, quit,
    setting,      // change the highlighted setting: a step to the left or right
    slide,        // set the highlighted slider to slide_to()
    key_edit,     // keys page: the highlighted line waits for a key (capturing() is true from now on)
    key_defaults  // keys page: put back the default keys (asked once, like Quit)
};

enum class Kind { choice, slider, toggle };

// What the page shows; the window fills it in before each drawing.
struct Values {
    struct Row {
        std::string label, value;
        Kind kind = Kind::choice;
        double fraction = 0.0;  // slider: 0..1; toggle: 0 or 1
        std::string note;       // what the highlighted row has to say
    };
    std::vector<Row> rows;  // the settings page that is open (tab()), or the keys page: one row per button with its keys
    std::string key_note;   // keys page: what the last change did
    std::string status;     // top right: "28 fps"
    bool controller = false, playstation = false;  // the hints name the buttons of what was used last
};

// The menu's picture: straight (not premultiplied) RGBA, one std::uint32_t per pixel with red in the low byte, placed at x, y in window pixels.
struct Picture {
    std::vector<std::uint32_t> rgba;
    int width = 0, height = 0, x = 0, y = 0;
};

constexpr int kTabs = 6;  // settings pages: Picture, Colour, Display, Sound, Controllers, Speed

class Menu {
public:
    bool is_open() const { return open_; }
    void open();
    void close() { open_ = false; }
    void move(int delta);          // up (-1) and down (+1), round at the ends
    Command choose();              // Enter, Cross: what the highlighted thing does (Quit asks once: the first time it only arms itself)
    Command side(int step);        // left and right: a setting's step, or from the list into the page
    void page(int delta);          // the shoulder buttons, Page Up / Down: the next settings page
    bool back();                   // from the page to the list; false when already there
    int tab() const;               // the settings page that is shown (0 to kTabs - 1), or -1
    bool on_keys_page() const;
    int row() const { return row_; }
    void set_rows(int count);      // how many lines the open page has (the window knows)
    bool capturing() const { return capturing_; }  // a line waits for the next key or mouse button
    void stop_capture() { capturing_ = false; }

    // the mouse, in window pixels
    bool hover(int x, int y);              // true when something changed and the menu must be drawn again
    Command press(int x, int y, int &step);  // the left button; step is -1 or 1 for a setting
    bool dragging() const { return drag_; }
    Command drag(int x);                   // the pointer moved with the button held on a slider
    void release() { drag_ = false; }
    double slide_to() const { return slide_; }

    void draw(int window_width, int window_height, const Values &values, Picture &out);
    // One line of text in a small panel: at the top of the window ("Saved", "Loaded"), or in its corner (the FPS counter)
    static void draw_note(int window_width, int window_height, const std::string &text, Picture &out, bool corner = false);

private:
    struct Hit {
        int x, y, w, h;
        enum What { list, line, less, more, slider } what;
        int index;
        bool in(int px, int py) const { return px >= x && px < x + w && py >= y && py < y + h; }
    };
    const Hit *find(int x, int y) const;
    void select(int item);
    void fit();
    int lines() const { return rows_ + (on_keys_page() ? 1 : 0); }  // the keys page ends with "Put back the default keys"

    bool open_ = false;
    int item_ = 0;           // the highlighted item of the list
    bool in_page_ = false;   // the highlight is in the page
    int row_ = 0, rows_ = 0, top_ = 0, shown_ = 0;
    int hover_ = -1;         // the list's item under the pointer
    bool armed_ = false;     // Quit or the default keys were chosen once; anything else takes it back
    bool capturing_ = false, drag_ = false;
    double slide_ = 0.0;
    std::vector<Hit> hits_;  // where the last drawing put things; later ones lie on top
};

}  // namespace quickmenu
