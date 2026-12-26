#!/usr/bin/env python3
"""
v0.94.0 Pixel Asset Generator for DeskPet:
- 24 pure freshwater river/lake fish sprites (40x24, ZERO sea/saltwater fish!)
- 5 Minecraft-style dark-gray recessed empty equipment slot silhouettes (32x32)
- 2 bobbers (red-white classic + night luminous glow)
- 3 held pier fishing rods (bamboo / carbon / master) + 1 neighbor co-op rod
All saved under Assets/fishing/ so Assets/room/*.png top-level count stays 55!
"""
import math
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "fishing")
os.makedirs(OUT, exist_ok=True)


def save_px(img: Image.Image, name: str):
    img.save(os.path.join(OUT, name), "PNG")


def draw_outlined(w, h, draw_fn, outline=(36, 32, 28, 255)):
    base = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(base)
    draw_fn(d)
    if outline is None:
        return base
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = base.load()
    opx = out.load()
    for y in range(h):
        for x in range(w):
            if px[x, y][3] > 0:
                opx[x, y] = px[x, y]
            else:
                # 4-neighbor pixel outline
                hit = False
                for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3] > 0:
                        hit = True
                        break
                if hit:
                    opx[x, y] = outline
    return out


def make_fish(
    body_w, body_h,
    back_col, mid_col, belly_col, fin_col,
    tail_len=7, tail_fork=True,
    stripes=None, spots=None, lateral_band=None,
    whiskers=False, big_head=False, eel_mode=False,
    dorsal_long=False, gold_crown_sheen=False,
    eye_col=(245, 240, 210, 255), mouth_up=False
):
    W, H = 40, 24

    def _draw(d: ImageDraw.ImageDraw):
        cy = H // 2
        if eel_mode:
            # Sinuous undulating freshwater river eel / loach silhouette
            pts = []
            for x in range(5, 35):
                t = (x - 5) / 29.0
                y = cy + math.sin(t * math.pi * 2.2) * 3.0
                thick = max(1.6, body_h * (1.0 - 0.55 * (t ** 1.6)))
                pts.append((x, y, thick))
            # Tail fin fringe
            for x, y, th in pts[14:]:
                d.line([(int(x), int(y - th - 1)), (int(x), int(y + th + 1))], fill=fin_col)
            for x, y, th in pts:
                for dy in range(-int(th), int(th) + 1):
                    c = back_col if dy < -th * 0.3 else (belly_col if dy > th * 0.35 else mid_col)
                    d.point((int(x), int(y + dy)), fill=c)
            # Small pectoral fin near head
            hx, hy, hth = pts[2]
            d.polygon([(int(hx + 2), int(hy + 1)), (int(hx + 6), int(hy + 4)), (int(hx + 5), int(hy + 1))], fill=fin_col)
            # Spots/mottle if requested
            if spots:
                for i in range(4, len(pts) - 3, 4):
                    sx, sy, _ = pts[i]
                    d.rectangle([int(sx), int(sy - 1), int(sx + 1), int(sy)], fill=spots)
            if whiskers:
                d.line([(5, int(hy + 1)), (2, int(hy + 3))], fill=fin_col)
                d.line([(6, int(hy + 2)), (3, int(hy + 4))], fill=fin_col)
            # Eye
            d.rectangle([7, int(hy - 1), 8, int(hy)], fill=eye_col)
            d.point((7, int(hy - 1)), fill=(20, 20, 24, 255))
            return

        # Standard freshwater fish facing LEFT (head on left, tail on right)
        head_x = max(5, 19 - body_w // 2)
        tail_base_x = min(31, head_x + body_w)
        # Tail fin
        tx1 = tail_base_x - 1
        tx2 = min(38, tail_base_x + tail_len)
        th = max(4, int(body_h * 0.78))
        if tail_fork:
            d.polygon([
                (tx1, cy - 2), (tx2, cy - th), (tx2 - 3, cy), (tx2, cy + th), (tx1, cy + 2)
            ], fill=fin_col)
        else:
            d.polygon([
                (tx1, cy - 2), (tx2, cy - th + 1), (tx2 + 1, cy), (tx2, cy + th - 1), (tx1, cy + 2)
            ], fill=fin_col)

        # Dorsal fin
        if dorsal_long:
            d.polygon([
                (head_x + 5, cy - body_h // 2 + 1),
                (head_x + 8, cy - body_h // 2 - 4),
                (tail_base_x - 3, cy - body_h // 2 - 3),
                (tail_base_x - 1, cy - body_h // 2 + 2)
            ], fill=fin_col)
        else:
            dx1 = head_x + body_w // 3
            dx2 = dx1 + max(5, body_w // 3)
            d.polygon([
                (dx1, cy - body_h // 2 + 1),
                (dx1 + 2, cy - body_h // 2 - 4),
                (dx2 + 1, cy - body_h // 2 - 2),
                (dx2, cy - body_h // 2 + 2)
            ], fill=fin_col)

        # Ventral / anal fins
        vx = head_x + body_w // 2
        d.polygon([
            (vx, cy + body_h // 2 - 1), (vx + 3, cy + body_h // 2 + 3), (vx + 6, cy + body_h // 2 - 1)
        ], fill=fin_col)
        d.polygon([
            (head_x + 5, cy + 2), (head_x + 9, cy + 5), (head_x + 10, cy + 2)
        ], fill=fin_col)

        # Smooth pixel-shaded fish body
        for x in range(head_x, tail_base_x + 1):
            t = (x - head_x) / max(1, (tail_base_x - head_x))
            # Profile curve (optional bighead for 花鲢 / 大口鲶)
            if big_head:
                profile = math.sin(min(1.0, t * 1.15) * math.pi * 0.85)
                if t < 0.35:
                    profile = max(profile, 0.72 + t * 0.8)
            else:
                profile = math.sin(t * math.pi) ** 0.72
            half_h = max(1, int(round((body_h * 0.5) * max(0.24, profile))))
            for y in range(cy - half_h, cy + half_h + 1):
                ny = (y - cy) / max(1, half_h)
                if ny < -0.28:
                    col = back_col
                elif ny > 0.35:
                    col = belly_col
                else:
                    col = mid_col
                # Subtle scale shimmer
                if (x + y) % 4 == 0 and -0.25 <= ny <= 0.25:
                    col = tuple(min(255, c + 14) for c in col[:3]) + (255,)
                d.point((x, y), fill=col)

        # Lateral colored band (e.g. rainbow trout / opsariichthys)
        if lateral_band:
            d.line([(head_x + 4, cy), (tail_base_x - 2, cy)], fill=lateral_band)

        # Vertical stripes (e.g. river perch / opsariichthys / snakehead)
        if stripes:
            col_s, count = stripes
            span = max(6, body_w - 8)
            for i in range(count):
                sx = head_x + 6 + int(i * span / max(1, count))
                d.line([(sx, cy - body_h // 2 + 2), (sx, cy + 1)], fill=col_s)
                if body_h >= 11:
                    d.line([(sx + 1, cy - body_h // 2 + 2), (sx + 1, cy)], fill=col_s)

        # Spots (e.g. mandarin fish / lenok / bighead / pelteobagrus)
        if spots:
            for ox, oy in ((6, -2), (10, 0), (14, -2), (17, 1), (12, -3), (8, 1)):
                sx = head_x + ox
                if sx < tail_base_x - 2:
                    d.rectangle([sx, cy + oy, sx + 1, cy + oy + 1], fill=spots)

        # Gill curve
        gx = head_x + (6 if big_head else 4)
        d.line([(gx, cy - body_h // 4), (gx + 1, cy + body_h // 4)], fill=back_col)

        # Golden sheen highlight for Legendary River Kings
        if gold_crown_sheen:
            d.line([(head_x + 5, cy - body_h // 2 + 2), (tail_base_x - 4, cy - body_h // 2 + 2)], fill=(255, 246, 175, 255))

        # Whiskers / barbels (carp, catfish, pelteobagrus)
        if whiskers:
            d.line([(head_x + 1, cy + 1), (max(1, head_x - 3), cy + 3)], fill=fin_col)
            d.line([(head_x + 2, cy + 2), (max(1, head_x - 2), cy + 5)], fill=fin_col)

        # Upturned mouth notch for culter (翘嘴鲌)
        if mouth_up:
            d.point((head_x, cy - 1), fill=belly_col)

        # Crisp pixel eye
        ex = head_x + 2
        ey = cy - max(1, body_h // 6)
        d.rectangle([ex, ey, ex + 1, ey + 1], fill=eye_col)
        d.point((ex, ey), fill=(18, 18, 22, 255))

    return draw_outlined(W, H, _draw)


def gen_24_river_fish():
    specs = {
        # --- 8 Common Freshwater River Fish ---
        "fish_pseudorasbora.png": dict(body_w=16, body_h=6, back_col=(118, 130, 108, 255), mid_col=(176, 186, 166, 255), belly_col=(226, 230, 218, 255), fin_col=(150, 158, 140, 255), tail_len=5, lateral_band=(82, 92, 78, 255)),
        "fish_bleak.png": dict(body_w=19, body_h=6, back_col=(134, 160, 178, 255), mid_col=(214, 228, 236, 255), belly_col=(244, 248, 252, 255), fin_col=(182, 200, 212, 255), tail_len=6),
        "fish_crucian.png": dict(body_w=19, body_h=11, back_col=(132, 126, 86, 255), mid_col=(204, 198, 152, 255), belly_col=(238, 232, 204, 255), fin_col=(168, 152, 108, 255), tail_len=6),
        "fish_loach.png": dict(body_w=26, body_h=3.2, back_col=(112, 88, 60, 255), mid_col=(148, 122, 86, 255), belly_col=(196, 174, 136, 255), fin_col=(128, 104, 72, 255), eel_mode=True, whiskers=True, spots=(74, 56, 38, 255)),
        "fish_chub.png": dict(body_w=18, body_h=8, back_col=(98, 136, 120, 255), mid_col=(188, 212, 202, 255), belly_col=(236, 182, 162, 255), fin_col=(214, 140, 118, 255), tail_len=6),
        "fish_opsariichthys.png": dict(body_w=19, body_h=8, back_col=(66, 126, 134, 255), mid_col=(162, 206, 212, 255), belly_col=(242, 164, 116, 255), fin_col=(232, 136, 90, 255), tail_len=6, stripes=((58, 102, 142, 255), 5)),
        "fish_culter.png": dict(body_w=23, body_h=8, back_col=(110, 142, 164, 255), mid_col=(206, 224, 236, 255), belly_col=(245, 250, 255, 255), fin_col=(166, 188, 204, 255), tail_len=7, mouth_up=True),
        "fish_pelteobagrus.png": dict(body_w=20, body_h=9, back_col=(124, 106, 40, 255), mid_col=(228, 198, 68, 255), belly_col=(248, 232, 128, 255), fin_col=(166, 142, 52, 255), tail_len=6, whiskers=True, spots=(88, 72, 28, 255)),

        # --- 8 Classic Freshwater River Fish ---
        "fish_grass_carp.png": dict(body_w=25, body_h=10, back_col=(94, 114, 72, 255), mid_col=(154, 168, 118, 255), belly_col=(222, 220, 188, 255), fin_col=(126, 136, 94, 255), tail_len=7),
        "fish_red_carp.png": dict(body_w=23, body_h=11, back_col=(196, 68, 42, 255), mid_col=(236, 112, 62, 255), belly_col=(250, 206, 144, 255), fin_col=(222, 82, 52, 255), tail_len=7, whiskers=True),
        "fish_bighead.png": dict(body_w=23, body_h=12, back_col=(76, 74, 62, 255), mid_col=(142, 134, 106, 255), belly_col=(214, 204, 178, 255), fin_col=(104, 98, 80, 255), tail_len=7, big_head=True, spots=(62, 58, 48, 255)),
        "fish_silver_carp.png": dict(body_w=24, body_h=11, back_col=(136, 154, 166, 255), mid_col=(218, 228, 236, 255), belly_col=(248, 250, 252, 255), fin_col=(168, 182, 194, 255), tail_len=7),
        "fish_bream.png": dict(body_w=20, body_h=14, back_col=(92, 108, 122, 255), mid_col=(172, 186, 196, 255), belly_col=(232, 238, 242, 255), fin_col=(124, 138, 152, 255), tail_len=6),
        "fish_snakehead.png": dict(body_w=25, body_h=9, back_col=(54, 64, 52, 255), mid_col=(96, 110, 88, 255), belly_col=(176, 180, 156, 255), fin_col=(72, 82, 66, 255), tail_len=6, tail_fork=False, dorsal_long=True, spots=(36, 44, 34, 255)),
        "fish_perch.png": dict(body_w=21, body_h=11, back_col=(76, 112, 68, 255), mid_col=(142, 178, 112, 255), belly_col=(224, 228, 186, 255), fin_col=(226, 118, 62, 255), tail_len=6, stripes=((46, 72, 42, 255), 5)),
        "fish_catfish.png": dict(body_w=24, body_h=10, back_col=(66, 74, 82, 255), mid_col=(108, 118, 126, 255), belly_col=(188, 192, 192, 255), fin_col=(86, 94, 102, 255), tail_len=6, tail_fork=False, big_head=True, whiskers=True),

        # --- 5 Scarce Large Freshwater River Fish ---
        "fish_mandarin.png": dict(body_w=22, body_h=12, back_col=(136, 122, 54, 255), mid_col=(214, 194, 96, 255), belly_col=(244, 234, 176, 255), fin_col=(186, 156, 68, 255), tail_len=6, tail_fork=False, dorsal_long=True, spots=(84, 68, 30, 255)),
        "fish_lenok.png": dict(body_w=24, body_h=10, back_col=(74, 98, 92, 255), mid_col=(156, 178, 166, 255), belly_col=(236, 194, 172, 255), fin_col=(192, 118, 96, 255), tail_len=7, spots=(52, 62, 58, 255)),
        "fish_trout.png": dict(body_w=24, body_h=10, back_col=(68, 116, 128, 255), mid_col=(176, 206, 214, 255), belly_col=(242, 246, 248, 255), fin_col=(140, 172, 182, 255), tail_len=7, lateral_band=(236, 118, 146, 255), spots=(48, 76, 84, 255)),
        "fish_giant_catfish.png": dict(body_w=26, body_h=12, back_col=(82, 74, 58, 255), mid_col=(136, 124, 98, 255), belly_col=(208, 196, 164, 255), fin_col=(104, 92, 72, 255), tail_len=6, tail_fork=False, big_head=True, whiskers=True, spots=(64, 56, 42, 255)),
        "fish_river_eel.png": dict(body_w=29, body_h=3.8, back_col=(48, 76, 72, 255), mid_col=(88, 128, 118, 255), belly_col=(220, 212, 156, 255), fin_col=(72, 108, 98, 255), eel_mode=True, eye_col=(255, 224, 96, 255)),

        # --- 3 Legendary Freshwater River Fish Kings (Ultra-Rare!) ---
        "fish_king_black_carp.png": dict(body_w=27, body_h=13, back_col=(42, 56, 86, 255), mid_col=(76, 102, 138, 255), belly_col=(198, 184, 138, 255), fin_col=(56, 74, 112, 255), tail_len=8, gold_crown_sheen=True, eye_col=(255, 214, 72, 255)),
        "fish_king_gold_carp.png": dict(body_w=26, body_h=13, back_col=(214, 144, 24, 255), mid_col=(252, 206, 62, 255), belly_col=(255, 244, 174, 255), fin_col=(236, 88, 48, 255), tail_len=8, whiskers=True, gold_crown_sheen=True, eye_col=(255, 245, 210, 255)),
        "fish_king_elu.png": dict(body_w=27, body_h=11, back_col=(46, 98, 118, 255), mid_col=(154, 210, 224, 255), belly_col=(244, 248, 250, 255), fin_col=(228, 164, 56, 255), tail_len=8, mouth_up=True, gold_crown_sheen=True, eye_col=(255, 198, 48, 255)),
    }
    assert len(specs) == 24, f"Expected 24 pure river fish, got {len(specs)}"
    for fname, kw in specs.items():
        save_px(make_fish(**kw), fname)


def gen_mc_slot_silhouettes():
    """Generate 32x32 MC-style gray recessed silhouette icons matching the reference screenshot!"""
    SIL = (104, 104, 104, 255)
    EDGE = (74, 74, 74, 255)
    HI = (122, 122, 122, 255)

    def make_sil(fn):
        img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        fn(d)
        return img

    # 1. Headwear / Hat silhouette (like MC helmet outline!)
    def _head(d):
        d.rectangle([8, 6, 23, 18], fill=SIL, outline=EDGE)
        d.rectangle([6, 16, 25, 20], fill=SIL, outline=EDGE)
        d.rectangle([10, 12, 13, 15], fill=EDGE)
        d.rectangle([18, 12, 21, 15], fill=EDGE)
        d.rectangle([10, 8, 21, 9], fill=HI)

    # 2. Fishing Rod silhouette
    def _rod(d):
        for i in range(18):
            x = 7 + i
            y = 24 - i
            d.rectangle([x, y, x + 2, y + 2], fill=SIL, outline=EDGE)
        d.line([(25, 7), (25, 20)], fill=EDGE, width=2)
        d.rectangle([22, 19, 27, 24], fill=SIL, outline=EDGE)
        d.rectangle([8, 21, 12, 25], fill=HI, outline=EDGE)

    # 3. Line / Float bobber silhouette
    def _line(d):
        d.line([(16, 5), (16, 26)], fill=EDGE, width=2)
        d.ellipse([10, 10, 22, 22], fill=SIL, outline=EDGE)
        d.rectangle([12, 12, 20, 15], fill=HI)

    # 4. Creel / Landing Net silhouette
    def _aux(d):
        d.rectangle([7, 10, 24, 25], fill=SIL, outline=EDGE)
        d.rectangle([11, 6, 20, 10], fill=HI, outline=EDGE)
        for y in (14, 18, 22):
            d.line([(8, y), (23, y)], fill=EDGE)

    # 5. Offhand Bait / Shield-pouch silhouette (positioned bottom-right like MC shield slot!)
    def _bait(d):
        d.polygon([(8, 7), (24, 7), (24, 18), (16, 26), (8, 18)], fill=SIL, outline=EDGE)
        d.polygon([(11, 10), (21, 10), (21, 17), (16, 22), (11, 17)], fill=HI, outline=EDGE)

    save_px(make_sil(_head), "slot_head.png")
    save_px(make_sil(_rod), "slot_rod.png")
    save_px(make_sil(_line), "slot_line.png")
    save_px(make_sil(_aux), "slot_aux.png")
    save_px(make_sil(_bait), "slot_bait.png")


def gen_bobbers_and_rods():
    # Classic Red-White Bobber (14x18)
    def _bob_red(d):
        d.line([(7, 1), (7, 16)], fill=(70, 56, 44, 255), width=2)
        d.ellipse([2, 4, 11, 13], fill=(242, 240, 232, 255))
        d.chord([2, 4, 11, 13], 180, 360, fill=(224, 62, 52, 255))
        d.point((5, 6), fill=(255, 210, 198, 255))

    # Luminous Night Glow Bobber (14x18)
    def _bob_glow(d):
        d.line([(7, 1), (7, 16)], fill=(64, 92, 76, 255), width=2)
        d.ellipse([2, 4, 11, 13], fill=(116, 248, 158, 255))
        d.chord([2, 4, 11, 13], 180, 360, fill=(255, 242, 118, 255))
        d.point((5, 6), fill=(255, 255, 230, 255))

    save_px(draw_outlined(14, 18, _bob_red), "bobber_red.png")
    save_px(draw_outlined(14, 18, _bob_glow, outline=(28, 72, 48, 255)), "bobber_glow.png")

    # Held fishing rods (56x44) — handle at bottom-left (6,36), rod tip at top-right (52,6)
    def make_rod(shaft, hi, grip, reel):
        def _r(d):
            for i in range(44):
                x = 6 + i
                y = int(round(37 - i * 0.72))
                w = 2 if i < 16 else (1 if i < 34 else 0)
                c = grip if i < 10 else shaft
                d.rectangle([x, y, x + w, y + w], fill=c)
                if i % 9 == 0 and i >= 12:
                    d.point((x, y - 1), fill=hi)
            # Reel near grip
            d.ellipse([11, 31, 18, 38], fill=reel)
            d.point((14, 34), fill=hi)
            # Rod tip ring
            d.rectangle([50, 4, 52, 6], fill=hi)
        return draw_outlined(56, 44, _r)

    save_px(make_rod((188, 146, 76, 255), (236, 206, 132, 255), (118, 76, 42, 255), (156, 112, 62, 255)), "held_rod_bamboo.png")
    save_px(make_rod((66, 90, 126, 255), (152, 202, 242, 255), (42, 48, 60, 255), (218, 166, 62, 255)), "held_rod_carbon.png")
    save_px(make_rod((196, 68, 48, 255), (255, 224, 96, 255), (62, 34, 28, 255), (248, 202, 66, 255)), "held_rod_master.png")

    # Small neighbor co-op rod (44x34)
    def _nrod(d):
        for i in range(34):
            x = 4 + i
            y = int(round(29 - i * 0.74))
            d.rectangle([x, y, x + 1, y + 1], fill=(176, 136, 72, 255))
    save_px(draw_outlined(44, 34, _nrod), "neighbor_rod.png")


if __name__ == "__main__":
    gen_24_river_fish()
    gen_mc_slot_silhouettes()
    gen_bobbers_and_rods()
    files = sorted(os.listdir(OUT))
    print(f"Generated {len(files)} fishing assets in {OUT}")
