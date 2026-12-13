"""
Embroidery-style rendering engine.

Everything is drawn at SS x supersampling, then downsampled.  Shapes are drawn
as masks (PIL), then "stitched": each region is filled with rows of thread
whose direction, length, thread width and colours are controllable.  Layers can
be made horizontally seamless (period = layer width) so they tile for parallax.
"""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

SS = 2  # supersample factor


def hexc(h):
    h = h.lstrip('#')
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], dtype=np.float32)


def _hash(a, b, seed):
    a = a.astype(np.int64).astype(np.uint64)
    b = b.astype(np.int64).astype(np.uint64)
    h = (a * np.uint64(73856093)) ^ (b * np.uint64(19349663)) ^ np.uint64((seed * 83492791) & 0xFFFFFFFF)
    h = h ^ (h >> np.uint64(13))
    h = h * np.uint64(1274126177)
    h = h ^ (h >> np.uint64(16))
    return ((h & np.uint64(0xFFFFFF)).astype(np.float32)) / float(0x1000000)


class Canvas:
    """RGBA float canvas at supersampled resolution."""

    def __init__(self, w, h, period=False, bg=None, period_y=False):
        self.w, self.h = w, h
        self.W, self.H = w * SS, h * SS
        self.period = self.W if period else None
        self.period_y = self.H if period_y else None
        self.rgb = np.zeros((self.H, self.W, 3), np.float32)
        self.a = np.zeros((self.H, self.W), np.float32)
        if bg is not None:
            self.rgb[:] = hexc(bg)
            self.a[:] = 1.0
        yy, xx = np.mgrid[0:self.H, 0:self.W]
        self.xx = xx.astype(np.float32)
        self.yy = yy.astype(np.float32)

    # ---------------------------------------------------------------- masks
    def mask(self, draw_fn):
        """draw_fn(draw, s) draws in *final-pixel* units scaled by s.  When the
        canvas is periodic the drawing is repeated at -w and +w so shapes wrap."""
        im = Image.new('L', (self.W, self.H), 0)
        d = ImageDraw.Draw(im)
        xs = [-self.w, 0, self.w] if self.period else [0]
        ys = [-self.h, 0, self.h] if self.period_y else [0]
        for sx in xs:
            for sy in ys:
                draw_fn(_ShiftDraw(d, sx, SS, sy))
        return np.asarray(im, np.float32) / 255.0

    # ------------------------------------------------------- stitch field
    def field(self, angle=0.0, tw=3.5, L=10.0, seed=1, lvar=0.35, slant=0.9, sl=None):
        """Compute stitch coordinates.  tw / L are in final pixels.
        lvar: per-row random stitch-length variation; slant: how diagonal the
        stitch ends are (satin look)."""
        tw = tw * SS
        L = L * SS
        x, y = (self.xx, self.yy) if sl is None else (self.xx[sl], self.yy[sl])
        P = self.period
        a = np.deg2rad(angle)
        vertical = abs(np.cos(a)) < 0.70710678
        if P is None:
            u = x * np.cos(a) + y * np.sin(a)
            v = -x * np.sin(a) + y * np.cos(a)
            row = np.floor(v / tw)
            rkey = row
            Lr = L * (1 + lvar * (_hash(rkey, rkey * 0 + 3, seed) * 2 - 1))
            fa = v / tw - row
            us = u + (fa - 0.5) * tw * slant
            off = _hash(rkey, rkey * 0 + 7, seed) * Lr
            st = np.floor((us + off) / Lr)
            aa = (us + off) / Lr - st
            uc = (st + 0.5) * Lr - off
            vc = (row + 0.5) * tw
            cx = uc * np.cos(a) - vc * np.sin(a)
            cy = uc * np.sin(a) + vc * np.cos(a)
            hr, hs = row, st
        elif not vertical:
            s = np.tan(a)
            n = int(round(s * P / tw))
            if self.period_y:
                n = 0
                Ny = max(1, int(round(self.period_y / tw)))
                tw = self.period_y / Ny
            s = n * tw / P
            v = y - s * x
            row = np.floor(v / tw)
            rkey = np.mod(row, n) if n != 0 else row
            if self.period_y:
                rkey = np.mod(row, Ny)
                row = rkey
            M0 = max(1, int(round(P / L)))
            Mr = np.maximum(1, np.round(M0 / (1 + lvar * (_hash(rkey, rkey * 0 + 3, seed) * 2 - 1))))
            Lr = P / Mr
            fa = v / tw - row
            us = x + (fa - 0.5) * tw * slant
            off = _hash(rkey, rkey * 0 + 7, seed) * Lr
            st = np.floor((us + off) / Lr)
            aa = (us + off) / Lr - st
            q = np.floor(st / Mr)
            hr = row + n * q
            hs = st - Mr * q
            uc = (st + 0.5) * Lr - off
            cx = np.mod(uc, P)
            cy = (row + 0.5) * tw + s * uc
        else:
            t = np.tan(np.pi / 2 - a)
            N = max(1, int(round(P / tw)))
            tw = P / N
            v = x - t * y
            row = np.floor(v / tw)
            rkey = np.mod(row, N)
            Lr = L * (1 + lvar * (_hash(rkey, rkey * 0 + 3, seed) * 2 - 1))
            fa = v / tw - row
            us = y + (fa - 0.5) * tw * slant
            off = _hash(rkey, rkey * 0 + 7, seed) * Lr
            st = np.floor((us + off) / Lr)
            aa = (us + off) / Lr - st
            hr, hs = rkey, st
            uc = (st + 0.5) * Lr - off
            cy = uc
            cx = np.mod((row + 0.5) * tw + t * uc, P)
        h1 = _hash(hr, hs, seed + 11)
        h2 = _hash(hr, hs, seed + 23)
        return dict(fa=fa, aa=aa, cx=cx / SS, cy=cy / SS, h1=h1, h2=h2, tw=tw, L=Lr)

    @staticmethod
    def shade(f, depth=1.0, gap=0.06):
        fa, aa = f['fa'], f['aa']
        across = np.sqrt(np.clip(1.0 - (2 * fa - 1) ** 2, 0, 1))
        s = 0.72 + 0.34 * across
        # stitch ends
        g = np.minimum(aa, 1 - aa)
        s = s * (1 - 0.26 * np.clip(1 - g / gap, 0, 1))
        # fibre strands running along the thread + twist sheen
        s = s + 0.045 * np.sin(2 * np.pi * fa * 3.0)
        s = s + 0.05 * np.sin(2 * np.pi * (aa * f['L'] / (f['tw'] * 1.6) + fa * 1.5))
        # slight sheen toward stitch middle
        s = s + 0.05 * np.sin(np.pi * aa)
        return 1 + (s - 1) * depth

    # ------------------------------------------------------------- painting
    def bbox(self, m, pad=0):
        ys = np.flatnonzero(m.max(axis=1) > 0.002)
        if len(ys) == 0:
            return None
        xs = np.flatnonzero(m.max(axis=0) > 0.002)
        y0 = max(0, ys[0] - pad); y1 = min(self.H, ys[-1] + 1 + pad)
        x0 = max(0, xs[0] - pad); x1 = min(self.W, xs[-1] + 1 + pad)
        # periodic shapes touching an edge: use full width so wrapping maths stays valid
        if (self.period and (x0 == 0 or x1 == self.W)):
            x0, x1 = 0, self.W
        if (self.period_y and (y0 == 0 or y1 == self.H)):
            y0, y1 = 0, self.H
        return (slice(y0, y1), slice(x0, x1))

    def stitch(self, m, colors, angle=0.0, tw=3.5, L=10.0, seed=1, t=None, dither=0.7,
               jitter=0.06, depth=1.0, shadow=0.0, gap=0.06, lvar=0.35, slant=0.9):
        """Fill mask m with stitched thread.
        colors: list of hex colours.  If t (callable(cx,cy)->0..1) given, the
        palette is used as a gradient with long-and-short dithering; otherwise
        each stitch randomly picks one of the colours (weighted to the first)."""
        if isinstance(colors, str):
            colors = [colors]
        pal = np.stack([hexc(c) for c in colors])
        sl = self.bbox(m)
        if sl is None:
            return None
        f = self.field(angle, tw, L, seed, lvar, slant, sl)
        K = len(colors)
        if t is not None:
            tv = np.clip(t(f['cx'], f['cy']), 0, 1)
            idx = np.floor(tv * (K - 1) + 0.5 + (f['h1'] - 0.5) * dither)
        else:
            if K == 1:
                idx = np.zeros_like(f['h1'])
            else:
                idx = np.floor(f['h1'] ** 1.6 * K)
        idx = np.clip(idx, 0, K - 1).astype(np.int32)
        col = pal[idx]
        sh = self.shade(f, depth, gap) * (1 + (f['h2'] - 0.5) * 2 * jitter)
        col = np.clip(col * sh[..., None], 0, 1)
        if shadow > 0:
            self.drop_shadow(m, shadow)
        self.paint(m, col, sl)
        return f

    def paint(self, m, col, sl=None):
        if sl is None:
            sl = self.bbox(m)
            if sl is None:
                return
        mm = m[sl]
        m3 = mm[..., None]
        if np.ndim(col) == 1:
            col = col[None, None, :]
        self.rgb[sl] = self.rgb[sl] * (1 - m3) + col * m3
        self.a[sl] = np.maximum(self.a[sl], mm)

    def drop_shadow(self, m, strength=0.35, dx=1.5, dy=2.5, blur=2.0):
        sl = self.bbox(m, pad=int((blur * 3 + max(dx, dy) + 2) * SS))
        if sl is None:
            return
        wrap_x = bool(self.period) and (sl[1].stop - sl[1].start == self.W)
        wrap_y = bool(self.period_y) and (sl[0].stop - sl[0].start == self.H)
        mm = m[sl]
        ix, iy = int(round(dx * SS)), int(round(dy * SS))
        sm = np.roll(mm, ix, axis=1) if wrap_x else np.pad(mm, ((0, 0), (ix, 0)))[:, :mm.shape[1]]
        sm = np.roll(sm, iy, axis=0) if wrap_y else np.pad(sm, ((iy, 0), (0, 0)))[:mm.shape[0]]
        sm = ndimage.gaussian_filter(sm, blur * SS, mode=('wrap' if wrap_y else 'constant',
                                                         'wrap' if wrap_x else 'constant'))
        sm = sm * (1 - mm)
        self.rgb[sl] = self.rgb[sl] * (1 - strength * sm[..., None])

    def outline(self, m, width=1.5, color='#241c22', inside=False, seed=99, tw=1.6, L=4.0, angle=45):
        """Dark thread outline around a mask (outside by default)."""
        sl = self.bbox(m, pad=int(width * SS) + 4)
        if sl is None:
            return
        full_w = (sl[1].stop - sl[1].start == self.W)
        full_h = (sl[0].stop - sl[0].start == self.H)
        sub = np.zeros_like(m)
        mb_full = m > 0.5
        mb = mb_full[sl]
        if inside:
            d = ndimage.distance_transform_edt(mb)
            ring = (d > 0) & (d <= width * SS)
        else:
            wx = self.period and full_w
            wy = self.period_y and full_h
            if wx or wy:
                pad = int(width * SS) + 2
                ext = mb
                if wx:
                    ext = np.concatenate([ext[:, -pad:], ext, ext[:, :pad]], axis=1)
                if wy:
                    ext = np.concatenate([ext[-pad:], ext, ext[:pad]], axis=0)
                d = ndimage.distance_transform_edt(~ext)
                if wx:
                    d = d[:, pad:-pad]
                if wy:
                    d = d[pad:-pad]
            else:
                d = ndimage.distance_transform_edt(~mb)
            ring = (d > 0) & (d <= width * SS)
        rm = ndimage.gaussian_filter(ring.astype(np.float32), 0.6)
        sub[sl] = rm
        self.stitch(sub, [color], angle=angle, tw=tw, L=L, seed=seed, jitter=0.05, depth=0.6)

    def satin_edge(self, m, width, colors, side='top', seed=5, tw=1.8, angle=None):
        """Satin-stitched border band inside the mask edge (like a patch border)."""
        mb = m > 0.5
        d = ndimage.distance_transform_edt(mb)
        band = ((d > 0) & (d <= width * SS)).astype(np.float32)
        if side == 'top':
            # keep only the part of the band near the top surface
            gy = np.zeros_like(d)
            gy[1:] = d[1:] - d[:-1]
            band = band * (gy > -0.2)
        band = ndimage.gaussian_filter(band, 0.6)
        self.stitch(band, colors, angle=90 if angle is None else angle, tw=tw, L=width * 1.4, seed=seed,
                    jitter=0.06, gap=0.12)

    # -------------------------------------------------------------- output
    def fabric(self, color='#e8dcc0', alpha=1.0):
        """Linen weave under everything (only visible where nothing stitched)."""
        c = hexc(color)
        wx = 0.5 + 0.5 * np.sin(self.xx * 2 * np.pi / (2.2 * SS))
        wy = 0.5 + 0.5 * np.sin(self.yy * 2 * np.pi / (2.2 * SS))
        tex = 0.9 + 0.1 * (wx * wy)
        self.rgb = c[None, None, :] * tex[..., None]
        self.a[:] = alpha

    def image(self):
        rgb = np.clip(self.rgb, 0, 1)
        a = np.clip(self.a, 0, 1)
        # premultiply for correct downsampling, then un-premultiply
        pm = np.concatenate([rgb * a[..., None], a[..., None]], axis=2)
        im = Image.fromarray((pm * 255 + 0.5).astype(np.uint8), 'RGBA')
        if self.period or self.period_y:
            # pad with wrapped copy so the resampling filter is seamless
            pad = 8 * SS
            arr = np.asarray(im)
            px = pad if self.period else 0
            py = pad if self.period_y else 0
            if px:
                arr = np.concatenate([arr[:, -px:], arr, arr[:, :px]], axis=1)
            if py:
                arr = np.concatenate([arr[-py:], arr, arr[:py]], axis=0)
            big = Image.fromarray(np.ascontiguousarray(arr), 'RGBA')
            small = big.resize(((self.W + 2 * px) // SS, (self.H + 2 * py) // SS), Image.LANCZOS)
            small = small.crop((px // SS, py // SS, px // SS + self.w, py // SS + self.h))
        else:
            small = im.resize((self.w, self.h), Image.LANCZOS)
        arr = np.asarray(small).astype(np.float32) / 255.0
        al = arr[..., 3:4]
        rgb = np.where(al > 1e-4, arr[..., :3] / np.maximum(al, 1e-4), 0)
        # crisp alpha edges: anything nearly opaque becomes opaque
        al = np.where(al > 0.97, 1.0, al)
        al = np.where(al < 0.02, 0.0, al)
        out = np.concatenate([np.clip(rgb, 0, 1), al], axis=2)
        return Image.fromarray((out * 255 + 0.5).astype(np.uint8), 'RGBA')


class _ShiftDraw:
    """Wraps ImageDraw: coordinates in final pixels, scaled by SS and shifted."""

    def __init__(self, d, shift, s, dy=0):
        self.d, self.sh, self.s, self.dy = d, shift, s, dy

    def _p(self, pts):
        return [((x + self.sh) * self.s, (y + self.dy) * self.s) for x, y in pts]

    def _b(self, box):
        x0, y0, x1, y1 = box
        return [(x0 + self.sh) * self.s, (y0 + self.dy) * self.s, (x1 + self.sh) * self.s, (y1 + self.dy) * self.s]

    def poly(self, pts, fill=255):
        self.d.polygon(self._p(pts), fill=fill)

    def ellipse(self, box, fill=255):
        self.d.ellipse(self._b(box), fill=fill)

    def rect(self, box, fill=255):
        b = self._b(box)
        self.d.rectangle([b[0], b[1], b[2] - 1, b[3] - 1], fill=fill)

    def rrect(self, box, r, fill=255):
        b = self._b(box)
        self.d.rounded_rectangle([b[0], b[1], b[2] - 1, b[3] - 1], radius=r * self.s, fill=fill)

    def line(self, pts, width=1, fill=255):
        self.d.line(self._p(pts), fill=fill, width=max(1, int(round(width * self.s))), joint='curve')

    def pieslice(self, box, a0, a1, fill=255):
        self.d.pieslice(self._b(box), a0, a1, fill=fill)

    def chord(self, box, a0, a1, fill=255):
        self.d.chord(self._b(box), a0, a1, fill=fill)


# ---------------------------------------------------------------- helpers
def ridge(x0, x1, base, rng, amp, freq_list, step=4, period=None):
    """Polyline for a mountain/hill top, closed down to `base`.  If period is
    given, uses integer harmonics so the ridge wraps seamlessly."""
    xs = np.arange(x0, x1 + step, step, dtype=np.float32)
    ys = np.zeros_like(xs)
    for i, (f, a) in enumerate(freq_list):
        ph = rng.uniform(0, 2 * np.pi)
        if period:
            k = max(1, round(period * f))
            ys += a * np.sin(2 * np.pi * k * xs / period + ph)
        else:
            ys += a * np.sin(2 * np.pi * f * xs + ph)
    ys = ys / max(1e-6, sum(abs(a) for _, a in freq_list)) * amp
    pts = list(zip(xs.tolist(), ys.tolist()))
    return pts


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)
