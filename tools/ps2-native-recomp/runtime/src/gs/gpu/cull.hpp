#pragma once

// Shapes that cannot change the picture in a tile. Smoke, glow and light are drawn as dozens of big layers of one texture whose edges (and, when the
// layer is fading, nearly all of it) are so faint that the GS adds exactly 0: the product of colour and alpha is cut to a whole number. Jumanji's
// main menu covers every pixel about 48 times a frame this way, and two thirds of those pixels add nothing. The tile lists (tiles.cpp) leave such a
// shape out of the tiles where that is certain, so the chip never sees it; the picture is the same bit for bit.
//
// What it needs: the largest alpha and the largest colour value inside any rectangle of the texture (Bounds). gpu.cpp reads a decoded texture back
// from the chip once, a few frames after it is first used this way, and keeps the table with the decoded texture.

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <vector>

namespace ps2::gs::gpu::cull {

struct Max {
    std::uint32_t a, c;  // the largest alpha and the largest of red, green and blue
};

// Level k (1 ..) holds, for every texel, the two maxima over the 2^k x 2^k texels from it, going round at the edges.
struct Bounds {
    std::uint32_t tw = 0, th = 0, levels = 0;
    Max all{0, 0};
    std::vector<std::uint8_t> table;  // level after level, rows of (alpha, colour) pairs

    void build(const std::uint32_t *texels, std::uint32_t log_w, std::uint32_t log_h) {
        tw = log_w, th = log_h;
        levels = std::max(1u, std::max(tw, th));
        const std::uint32_t w = 1u << tw, h = 1u << th, size = w * h * 2;
        table.resize(static_cast<std::size_t>(size) * levels);
        std::vector<std::uint8_t> base(size);
        all = {0, 0};
        for (std::uint32_t i = 0; i < w * h; ++i) {
            const std::uint32_t v = texels[i], a = v >> 24, c = std::max({v & 0xFFu, (v >> 8) & 0xFFu, (v >> 16) & 0xFFu});
            base[i * 2] = static_cast<std::uint8_t>(a);
            base[i * 2 + 1] = static_cast<std::uint8_t>(c);
            all = {std::max(all.a, a), std::max(all.c, c)};
        }
        const std::uint8_t *from = base.data();
        for (std::uint32_t k = 1; k <= levels; ++k) {
            std::uint8_t *to = table.data() + static_cast<std::size_t>(size) * (k - 1);
            const std::uint32_t step = 1u << (k - 1);
            for (std::uint32_t y = 0; y < h; ++y) {
                const std::uint8_t *r0 = from + y * w * 2, *r1 = from + ((y + step) & (h - 1)) * w * 2;
                for (std::uint32_t x = 0; x < w; ++x) {
                    const std::uint32_t x1 = (x + step) & (w - 1);
                    for (std::uint32_t q = 0; q < 2; ++q) to[(y * w + x) * 2 + q] = std::max(std::max(r0[x * 2 + q], r0[x1 * 2 + q]), std::max(r1[x * 2 + q], r1[x1 * 2 + q]));
                }
            }
            from = to;
        }
    }
    // At least the maxima over the texels x0 .. x1, y0 .. y1 (inside the texture; with `round` they may go past its end and come back at its start).
    Max over(int x0, int x1, int y0, int y1) const {
        const int n = std::max(x1 - x0, y1 - y0) + 1;
        if (n >= (2 << (levels - 1))) return all;
        const std::uint32_t k = n <= 4 ? 1u : 31u - static_cast<std::uint32_t>(__builtin_clz(static_cast<unsigned>(n - 1)));  // 2^k < n <= 2^(k + 1)
        const std::uint8_t *t = table.data() + (static_cast<std::size_t>(2u) << (tw + th)) * (k - 1);
        const int size = 1 << k, mx = (1 << tw) - 1, my = (1 << th) - 1;
        const int xb = std::max(x0, x1 - size + 1) & mx, yb = std::max(y0, y1 - size + 1) & my;
        x0 &= mx, y0 &= my;
        const std::uint8_t *p = t + ((y0 << tw) + x0) * 2, *q = t + ((y0 << tw) + xb) * 2, *r = t + ((yb << tw) + x0) * 2, *s = t + ((yb << tw) + xb) * 2;
        return {std::max({p[0], q[0], r[0], s[0]}), std::max({p[1], q[1], r[1], s[1]})};
    }
};

// What the lists need to know about a set-up whose faint pixels change nothing (setup_rule). A shape's record names its rule in the top half of word 1.
struct Rule {
    const Bounds *bounds = nullptr;
    int alpha = -1;       // a pixel whose alpha is at most this changes nothing
    bool adds = false;    // colour * alpha is added: a pixel where that comes to less than 128 (one after the shift) adds nothing
    bool fst = false;
    std::uint8_t wrap_u = 0, wrap_v = 0;  // 0 round, 1 and 2 held between lo and hi
    int lo_u = 0, hi_u = 0, lo_v = 0, hi_v = 0;

    // Whether texels up to `m` under a corner colour up to `colour` (and alpha up to `alpha_v`) change nothing.
    bool nothing(Max m, std::uint32_t colour, std::uint32_t alpha_v) const {
        const std::uint32_t a = std::min(255u, (m.a * alpha_v) >> 7);
        if (static_cast<int>(a) <= alpha) return true;
        return adds && std::min(255u, (m.c * colour) >> 7) * a < 128u;
    }
};

// The rule of a set-up (words as in gpu.cpp) but for its texture's bounds; false when a faint pixel of it can change something.
inline bool setup_rule(const std::uint32_t *w, bool mip, Rule &r) {
    const std::uint32_t flags = w[0], modes = w[7];
    if (!(flags & 2u) || !(flags & 8192u) || ((modes >> 20) & 3u) != 0 || mip) return false;  // textured, the texture's alpha, modulate
    if (((modes >> 24) & 3u) == 3u || ((modes >> 26) & 3u) == 3u) return false;
    r = Rule{};
    if ((flags & 64u) && ((modes >> 4) & 3u) == 0) {  // the alpha test, a pixel that fails is dropped
        const std::uint32_t test = modes & 7u;
        if (test == 6u) r.alpha = static_cast<int>(w[8]);
        if (test == 5u) r.alpha = static_cast<int>(w[8]) - 1;
    }
    const bool depth = (flags & 512u) && !(flags & 32u);
    const bool alpha_kept = w[3] == 1u || (w[3] == 0u && (w[4] >> 24) == 0xFFu);
    if ((flags & 8u) && !(flags & 1024u) && !depth && alpha_kept) {
        const std::uint32_t blend = (modes >> 12) & 255u;
        if (blend == 0x48u && !(flags & 4u)) r.adds = true;                       // Cs * As + Cd
        if (blend == 0x48u || blend == 0x44u) r.alpha = std::max(r.alpha, 0);  // and (Cs - Cd) * As + Cd
    }
    if (!r.adds) return false;  // (cut-out textures too have empty parts, but asking costs more than it saves)
    const int width = 1 << (w[15] & 0xFFu), height = 1 << (w[15] >> 8);
    r.fst = flags & 16u;
    const auto axis = [](std::uint32_t mode, std::uint32_t region, int size, std::uint8_t &wrap, int &lo, int &hi) {
        wrap = static_cast<std::uint8_t>(mode);
        lo = mode == 2 ? static_cast<int>(region & 0xFFFFu) : 0;
        hi = mode == 2 ? static_cast<int>(region >> 16) : size - 1;
        return lo <= hi && hi < size;
    };
    return axis((modes >> 24) & 3u, w[18], width, r.wrap_u, r.lo_u, r.hi_u) && axis((modes >> 26) & 3u, w[19], height, r.wrap_v, r.lo_v, r.hi_v);
}

// One triangle under a rule: its texture coordinates as planes over the screen, and the largest corner colour and alpha.
struct Shape {
    typedef float F4 __attribute__((vector_size(16)));
    typedef std::int32_t I4 __attribute__((vector_size(16)));
    static constexpr std::uint32_t kFaint = 24;
    const Rule *rule;
    std::uint32_t colour, alpha;
    double s0, sx, sy, t0, tx, ty, q0, qx, qy;
    double q_floor, margin, grow;
    bool whole = false;  // it changes nothing anywhere
    bool tiles = false;  // worth asking about its tiles

    Shape(const Rule &r, const std::uint32_t *rec, double reach) : rule(&r), grow(reach) {
        const auto f = [&](int i) {
            float v;
            std::memcpy(&v, rec + i, 4);
            return static_cast<double>(v);
        };
        colour = alpha = 0;
        for (int i = 12; i < 15; ++i) {
            colour = std::max({colour, rec[i] & 0xFFu, (rec[i] >> 8) & 0xFFu, (rec[i] >> 16) & 0xFFu});
            alpha = std::max(alpha, rec[i] >> 24);
        }
        if (r.nothing(r.bounds->all, colour, alpha)) {
            whole = true;
            return;
        }
        const double x0 = f(4), y0 = f(5), x1 = f(6) - x0, y1 = f(7) - y0, x2 = f(8) - x0, y2 = f(9) - y0;
        const double area = x1 * y2 - x2 * y1;
        if (!(std::fabs(area) > 1e-3)) return;
        const double inv = 1.0 / area, u = r.fst ? 1.0 / 16.0 : static_cast<double>(1u << r.bounds->tw), v = r.fst ? 1.0 / 16.0 : static_cast<double>(1u << r.bounds->th);
        const auto plane = [&](int i, double scale, double &p0, double &px, double &py) {
            const double a = f(i) * scale, b = f(i + 3) * scale - a, c = f(i + 6) * scale - a;
            px = (b * y2 - c * y1) * inv;
            py = (c * x1 - b * x2) * inv;
            p0 = a - px * x0 - py * y0;
        };
        plane(15, u, s0, sx, sy);
        plane(16, v, t0, tx, ty);
        plane(17, 1.0, q0, qx, qy);
        const double qa = f(17), qb = f(20), qc = f(23);
        const double q_max = std::max({qa, qb, qc}), q_min = std::min({qa, qb, qc});
        if (!(q_min > 0.0) || !(q_max < 1e30)) return;
        q_floor = q_max * 0.1;
        // The chip adds up 32-bit numbers: a long thin triangle's weights are off by up to about this much, and the coordinates with them.
        const double wide = std::max({0.0, x1, x2}) - std::min({0.0, x1, x2}), high = std::max({0.0, y1, y2}) - std::min({0.0, y1, y2});
        const double uv = std::max({std::fabs(f(15) * u), std::fabs(f(18) * u), std::fabs(f(21) * u), std::fabs(f(16) * v), std::fabs(f(19) * v), std::fabs(f(22) * v)}) / q_min;
        margin = 1.0 / 16.0 + (wide + 2.0) * (high + 2.0) * std::fabs(inv) * 1e-6 * 20.0 * uv;
        // Asking costs the processor about as much as drawing a tile of it costs the chip: only for layers that are faint all over.
        const std::uint32_t a = std::min(255u, (r.bounds->all.a * alpha) >> 7), most = (std::min(255u, (r.bounds->all.c * colour) >> 7) * a) >> 7;
        tiles = r.adds && most < kFaint && margin < 4.0 && uv < 1e5;  // (false for NaN too)
        const double ua = f(15) / qa * u, ub = f(18) / qb * u, uc = f(21) / qc * u, va = f(16) / qa * v, vb = f(19) / qb * v, vc = f(22) / qc * v;
        box = F4{static_cast<float>(std::min({ua, ub, uc})), static_cast<float>(std::min({va, vb, vc})), static_cast<float>(-std::max({ua, ub, uc})), static_cast<float>(-std::max({va, vb, vc}))};
        spare = static_cast<float>(0.5 + margin);
    }
    // Asks about the tiles of one row, left to right: step(x) says whether the shape changes nothing between the place of the last call (or start) and x.
    struct Row {
        const Shape &s;
        F4 at_q, at_s, at_t;  // the planes at x = 0, each at the row's two ends (lanes 0 and 1)
        bool good = false;

        Row(const Shape &shape, double y0, double y1, double tile) : s(shape), width(tile) {
            y0 -= s.grow, y1 += s.grow;
            const auto ends = [&](double p0, double py) { return F4{static_cast<float>(p0 + py * y0), static_cast<float>(p0 + py * y1), 0.0f, 0.0f}; };
            at_q = ends(s.q0, s.qy), at_s = ends(s.s0, s.sy), at_t = ends(s.t0, s.ty);
        }
        bool place(double x) {
            const float fx = static_cast<float>(x);
            const F4 q = at_q + fx * static_cast<float>(s.qx);
            const float floor_q = static_cast<float>(s.q_floor);
            const bool ok = q[0] > floor_q && q[1] > floor_q;
            const F4 d = __builtin_shufflevector(q, q, 0, 1, 0, 1);
            const F4 st = __builtin_shufflevector(at_s + fx * static_cast<float>(s.sx), at_t + fx * static_cast<float>(s.tx), 0, 1, 4, 5) / d;
            last = now, now = st;
            return ok;
        }
        void start(double x) { good = place(x - s.grow); }
        bool step(double x) {
            bool before = good;
            if (s.grow != 0.0) before = place(x - width - s.grow);  // the tiles' places overlap then
            good = place(x + s.grow);
            if (!before || !good) return false;
            const F4 lo2 = (F4)(((I4)last & (last < now)) | ((I4)now & ~(last < now))), hi2 = (F4)(((I4)last & (last > now)) | ((I4)now & ~(last > now)));
            const F4 lo = __builtin_shufflevector(lo2, -hi2, 0, 2, 4, 6), other = __builtin_shufflevector(lo2, -hi2, 1, 3, 5, 7);
            F4 m = (F4)(((I4)lo & (lo < other)) | ((I4)other & ~(lo < other)));  // lowest u, v, then minus the highest
            m = (F4)(((I4)m & (m > s.box)) | ((I4)s.box & ~(m > s.box)));        // and not past the shape's own
            const F4 f = __builtin_elementwise_floor(m - s.spare);
            const I4 n = __builtin_convertvector(f, I4);
            int ua = n[0], va = n[1], ub = -n[2], vb = -n[3];
            const Rule &r = *s.rule;
            if (r.wrap_u) ua = std::clamp(ua, r.lo_u, r.hi_u), ub = std::clamp(ub, r.lo_u, r.hi_u);
            if (r.wrap_v) va = std::clamp(va, r.lo_v, r.hi_v), vb = std::clamp(vb, r.lo_v, r.hi_v);
            return r.nothing(r.bounds->over(ua, ub, va, vb), s.colour, s.alpha);
        }
        F4 last{}, now{};
        double width;  // of a tile
    };
    F4 box{};          // the corners' lowest u and v, then minus their highest
    float spare = 1;  // texels on each side for the filter and for rounding
};

// The rules of the batches whose lists are not built yet, by number (1 .. 65535; 0 is none). Written by the drawing thread before it hands the records over.
constexpr std::uint32_t kRules = 65536;
inline std::vector<Rule> g_rules;

}
