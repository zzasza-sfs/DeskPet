#!/usr/bin/env python3
"""
v0.96.0 Visual & Art Overhaul Generator for DeskPet:
1. High-detail 2.5D Outdoor Vegetable Garden (380x170 -> 760x340, 4 real-time lighting phases)
   + 2.5D raised wooden-framed soil beds with furrows, drop shadows & wet sheen
2. Dedicated Full-Width Scenic Hill Freshwater Lake (380x170 -> 760x340, 4 real-time lighting phases)
   with layered mountains, waterfall, multi-depth water, cattails, lotus pads, perspective timber pier
   & Dusk/Night glowing lantern reflection pool
3. Upgraded Outdoor Village General Store porch storefront (380x110 -> 760x220, 4 phases)
4. Dedicated multi-frame Pet Action Sprites (Assets/pet_actions/) derived from the REAL pixel character:
   - farm_walk_0..3, farm_dig_0..3, farm_water_0..3, farm_harvest_0..3
   - fish_cast_0..3, fish_idle_0..3, fish_fight_0..3, fish_cheer_0..3
   - cook_chop_0..3, cook_wok_0..3
5. Original warm cedar-parchment Tackle Box slot watermarks (Assets/fishing/tackle_slot_*.png)
NOTE: Never modifies Assets/room/*.png top-level files (baseline stays exact 55)!
"""
import math
import os
import random
from PIL import Image, ImageDraw, ImageChops

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
YARD_OUT = os.path.join(ROOT, "Assets", "yard")
LAKE_OUT = os.path.join(ROOT, "Assets", "lake")
STORE_OUT = os.path.join(ROOT, "Assets", "store")
FISH_OUT = os.path.join(ROOT, "Assets", "fishing")
ACT_OUT = os.path.join(ROOT, "Assets", "pet_actions")
for d_ in (YARD_OUT, LAKE_OUT, STORE_OUT, FISH_OUT, ACT_OUT):
    os.makedirs(d_, exist_ok=True)


def lerp_col(c1, c2, t):
    t = max(0.0, min(1.0, t))
    return tuple(int(round(c1[i] + (c2[i] - c1[i]) * t)) for i in range(3))


def draw_gradient(d, x0, y0, x1, y1, top_c, bot_c):
    h = max(1, y1 - y0)
    for y in range(y0, y1 + 1):
        c = lerp_col(top_c, bot_c, (y - y0) / h) + (255,)
        d.line([(x0, y), (x1, y)], fill=c)


def draw_cloud(d, cx, cy, w, h, main_c, shade_c, hi_c):
    d.ellipse([cx - w // 2, cy - h // 2 + 2, cx + w // 2, cy + h // 2 + 2], fill=shade_c)
    d.ellipse([cx - w // 2, cy - h // 2, cx + w // 2, cy + h // 2], fill=main_c)
    d.ellipse([cx - w // 3, cy - h // 2 - 4, cx + w // 4, cy + h // 3], fill=main_c)
    d.ellipse([cx - w // 4, cy - h // 2 - 3, cx + w // 6, cy - h // 6], fill=hi_c)


def draw_pine_tree(d, cx, base_y, scale, dark_c, mid_c, hi_c, trunk_c, shadow_c):
    # Ground cast shadow
    d.ellipse([cx - int(11 * scale), base_y - 2, cx + int(14 * scale), base_y + 4], fill=shadow_c)
    # Trunk
    tw = max(2, int(3 * scale))
    d.rectangle([cx - tw // 2, base_y - int(8 * scale), cx + tw // 2, base_y + 1], fill=trunk_c)
    # 3 layered foliage tiers with pixel dither highlights
    for tier in range(3):
        ty = base_y - int((8 + tier * 7) * scale)
        hw = int((11 - tier * 2.5) * scale)
        th = int((10 - tier * 1.0) * scale)
        d.polygon([(cx - hw, ty), (cx, ty - th), (cx + hw, ty)], fill=dark_c)
        d.polygon([(cx - hw + 2, ty - 1), (cx - 1, ty - th + 1), (cx + hw // 2, ty - 1)], fill=mid_c)
        d.polygon([(cx - hw // 2, ty - 2), (cx - 1, ty - th + 2), (cx + 1, ty - 2)], fill=hi_c)


def draw_oak_tree(d, cx, base_y, scale, dark_c, mid_c, hi_c, trunk_c, shadow_c):
    d.ellipse([cx - int(14 * scale), base_y - 2, cx + int(16 * scale), base_y + 4], fill=shadow_c)
    tw = max(3, int(4 * scale))
    d.rectangle([cx - tw // 2, base_y - int(11 * scale), cx + tw // 2, base_y + 1], fill=trunk_c)
    r = int(12 * scale)
    cy = base_y - int(17 * scale)
    for ox, oy, rr in ((-r // 2, 2, int(r * 0.78)), (r // 2, 3, int(r * 0.72)), (0, -2, r)):
        d.ellipse([cx + ox - rr, cy + oy - rr, cx + ox + rr, cy + oy + rr], fill=dark_c)
    for ox, oy, rr in ((-r // 2, 0, int(r * 0.65)), (r // 3, 0, int(r * 0.60)), (-1, -4, int(r * 0.82))):
        d.ellipse([cx + ox - rr, cy + oy - rr, cx + ox + rr, cy + oy + rr], fill=mid_c)
    for ox, oy, rr in ((-r // 3, -4, int(r * 0.42)), (1, -7, int(r * 0.46))):
        d.ellipse([cx + ox - rr, cy + oy - rr, cx + ox + rr, cy + oy + rr], fill=hi_c)


def draw_soft_radial_glow(img: Image.Image, cx: int, cy: int, radius: int, color_rgb, max_alpha: int):
    overlay = Image.new("RGBA", img.size, (0, 0, 0, 0))
    od = ImageDraw.Draw(overlay)
    steps = 10
    for s in range(steps, 0, -1):
        r = int(radius * s / steps)
        a = int(max_alpha * ((1.0 - (s - 1) / steps) ** 1.6))
        od.ellipse([cx - r, cy - r, cx + r, cy + r], fill=color_rgb + (a,))
    return Image.alpha_composite(img, overlay)


# ==============================================================================
# 1. HIGH-DETAIL 2.5D OUTDOOR VEGETABLE GARDEN (380x170 -> 760x340, 4 phases)
# ==============================================================================
def gen_garden_scenes():
    W, H = 380, 170
    rng = random.Random(9601)
    palettes = {
        "morning": dict(
            sky_t=(132, 188, 240), sky_b=(248, 214, 178), sun=(255, 246, 186),
            cloud_m=(255, 244, 232, 255), cloud_s=(222, 202, 198, 255), cloud_h=(255, 252, 246, 255),
            mtn1=(132, 158, 186, 255), mtn2=(106, 154, 134, 255),
            hill_d=(84, 146, 86, 255), hill_m=(112, 176, 98, 255), hill_h=(148, 204, 114, 255),
            grass_t=(122, 186, 98), grass_b=(92, 154, 76),
            wood_h=(198, 148, 94, 255), wood_m=(164, 116, 68, 255), wood_d=(114, 76, 42, 255),
            shadow=(52, 92, 52, 110), lantern_on=False, night_tint=None
        ),
        "day": dict(
            sky_t=(78, 166, 238), sky_b=(182, 226, 252), sun=(255, 244, 142),
            cloud_m=(252, 254, 255, 255), cloud_s=(202, 222, 238, 255), cloud_h=(255, 255, 255, 255),
            mtn1=(124, 164, 196, 255), mtn2=(92, 152, 132, 255),
            hill_d=(74, 148, 76, 255), hill_m=(106, 182, 92, 255), hill_h=(146, 212, 110, 255),
            grass_t=(116, 190, 88), grass_b=(84, 156, 68),
            wood_h=(204, 152, 96, 255), wood_m=(168, 118, 68, 255), wood_d=(116, 78, 44, 255),
            shadow=(42, 86, 44, 115), lantern_on=False, night_tint=None
        ),
        "dusk": dict(
            sky_t=(92, 78, 136), sky_b=(246, 148, 94), sun=(255, 186, 86),
            cloud_m=(248, 174, 132, 255), cloud_s=(166, 102, 112, 255), cloud_h=(255, 216, 156, 255),
            mtn1=(98, 86, 122, 255), mtn2=(82, 94, 98, 255),
            hill_d=(68, 96, 68, 255), hill_m=(104, 124, 72, 255), hill_h=(148, 148, 78, 255),
            grass_t=(108, 132, 74), grass_b=(76, 102, 58),
            wood_h=(178, 118, 74, 255), wood_m=(138, 88, 54, 255), wood_d=(92, 56, 34, 255),
            shadow=(42, 48, 42, 130), lantern_on=True, night_tint=(240, 124, 62, 24)
        ),
        "night": dict(
            sky_t=(14, 22, 48), sky_b=(36, 52, 92), sun=(248, 244, 202),
            cloud_m=(52, 68, 106, 220), cloud_s=(32, 44, 76, 220), cloud_h=(84, 102, 142, 220),
            mtn1=(28, 42, 72, 255), mtn2=(26, 48, 64, 255),
            hill_d=(26, 54, 52, 255), hill_m=(38, 72, 64, 255), hill_h=(52, 92, 78, 255),
            grass_t=(42, 76, 66), grass_b=(28, 56, 52),
            wood_h=(112, 86, 62, 255), wood_m=(84, 62, 44, 255), wood_d=(52, 38, 28, 255),
            shadow=(14, 22, 32, 145), lantern_on=True, night_tint=(16, 26, 58, 52)
        ),
    }

    for phase, p in palettes.items():
        img = Image.new("RGB", (W, H), (0, 0, 0))
        d = ImageDraw.Draw(img, "RGBA")

        # 1. Sky
        draw_gradient(d, 0, 0, W, 62, p["sky_t"], p["sky_b"])
        if phase == "night":
            for sx, sy, br in ((24, 12, 255), (62, 18, 200), (118, 9, 255), (168, 22, 190),
                               (216, 11, 255), (272, 19, 220), (332, 10, 255), (356, 25, 190), (88, 28, 175)):
                d.point((sx, sy), fill=(255, 250, 220, br))
            # Glowing moon
            d.ellipse([292, 10, 310, 28], fill=p["sun"] + (255,))
            d.ellipse([298, 9, 312, 23], fill=p["sky_t"] + (255,))
        else:
            sun_x, sun_y = (298, 22) if phase == "day" else ((68, 34) if phase == "morning" else (306, 38))
            d.ellipse([sun_x - 10, sun_y - 10, sun_x + 10, sun_y + 10], fill=p["sun"] + (255,))

        draw_cloud(d, 98, 22, 46, 12, p["cloud_m"], p["cloud_s"], p["cloud_h"])
        draw_cloud(d, 212, 18, 56, 13, p["cloud_m"], p["cloud_s"], p["cloud_h"])
        draw_cloud(d, 336, 28, 38, 10, p["cloud_m"], p["cloud_s"], p["cloud_h"])

        # 2. Distant hazy mountain silhouettes
        mtn_pts = [(0, 62)]
        for x in range(0, W + 4, 4):
            y = 48 - int(math.sin(x * 0.022) * 8 + math.cos(x * 0.055) * 4)
            mtn_pts.append((x, y))
        mtn_pts.append((W, 62))
        d.polygon(mtn_pts, fill=p["mtn1"])

        # Midground rolling hills
        hill_pts = [(0, 74)]
        for x in range(0, W + 4, 4):
            y = 58 - int(math.sin(x * 0.018 + 1.2) * 7 + math.sin(x * 0.048) * 3)
            hill_pts.append((x, y))
        hill_pts.append((W, 74))
        d.polygon(hill_pts, fill=p["hill_d"])
        hill_pts2 = [(0, 76)]
        for x in range(0, W + 4, 4):
            y = 63 - int(math.cos(x * 0.02 + 0.5) * 5)
            hill_pts2.append((x, y))
        hill_pts2.append((W, 76))
        d.polygon(hill_pts2, fill=p["hill_m"])

        # 3. Lush textured meadow ground (y=68..170)
        draw_gradient(d, 0, 66, W, H, p["grass_t"], p["grass_b"])
        # Grass texture tufts & clover highlights
        grass_hi = lerp_col(p["grass_t"], (220, 240, 140), 0.28) + (180,)
        grass_sh = lerp_col(p["grass_b"], (24, 46, 26), 0.35) + (150,)
        for i in range(180):
            gx = rng.randint(4, W - 4)
            gy = rng.randint(70, H - 4)
            d.point((gx, gy), fill=grass_hi if i % 2 == 0 else grass_sh)
            if i % 4 == 0:
                d.point((gx + 1, gy - 1), fill=grass_hi)

        # 4. Scenic background trees along hillside (x=54..366)
        tree_d = p["hill_d"]
        tree_m = p["hill_m"]
        tree_h = p["hill_h"]
        draw_oak_tree(d, 72, 68, 1.05, tree_d, tree_m, tree_h, p["wood_d"], p["shadow"])
        draw_pine_tree(d, 126, 65, 0.95, tree_d, tree_m, tree_h, p["wood_d"], p["shadow"])
        draw_oak_tree(d, 214, 66, 1.12, tree_d, tree_m, tree_h, p["wood_d"], p["shadow"])
        draw_pine_tree(d, 266, 65, 1.0, tree_d, tree_m, tree_h, p["wood_d"], p["shadow"])
        draw_pine_tree(d, 356, 69, 1.15, tree_d, tree_m, tree_h, p["wood_d"], p["shadow"])

        # 5. Cozy Cottage Side Wall Peek on Far-Left (x=0..34, y=24..94) -> clicks return indoor!
        d.polygon([(0, 22), (38, 38), (38, 44), (0, 44)], fill=(182, 86, 64, 255))
        d.line([(0, 22), (38, 38)], fill=(116, 48, 36, 255), width=2)
        d.rectangle([0, 44, 32, 92], fill=(236, 222, 192, 255) if phase != "night" else (126, 120, 114, 255))
        d.rectangle([28, 44, 33, 92], fill=p["wood_d"])
        # Warm glowing cottage window
        win_c = (255, 226, 128, 255) if p["lantern_on"] else (136, 192, 226, 255)
        d.rectangle([8, 54, 22, 68], fill=win_c, outline=p["wood_d"])
        d.line([(15, 54), (15, 68)], fill=p["wood_m"])
        d.line([(8, 61), (22, 61)], fill=p["wood_m"])
        # Cobblestone doorstep & front walkway
        d.ellipse([2, 88, 40, 100], fill=(176, 168, 152, 255), outline=(104, 96, 86, 255))

        # 6. 3D Wooden Fence behind the 6x4 Farm Courtyard (x=34..304, y=64..76)
        d.rectangle([34, 74, 304, 78], fill=p["shadow"])
        d.rectangle([34, 67, 304, 69], fill=p["wood_h"])
        d.rectangle([34, 72, 304, 74], fill=p["wood_m"])
        for fx in range(36, 304, 16):
            d.rectangle([fx, 62, fx + 4, 76], fill=p["wood_m"], outline=p["wood_d"])
            d.line([(fx + 1, 63), (fx + 1, 75)], fill=p["wood_h"])

        # 7. Cozy Stone Water Well on Upper-Right (x=306..342, y=54..84)
        d.ellipse([306, 78, 342, 87], fill=p["shadow"])
        d.rectangle([310, 68, 338, 82], fill=(154, 154, 158, 255), outline=(82, 84, 90, 255))
        for wy in (72, 76, 80):
            d.line([(311, wy), (337, wy)], fill=(108, 110, 116, 255))
        d.rectangle([313, 55, 316, 68], fill=p["wood_d"])
        d.rectangle([332, 55, 335, 68], fill=p["wood_d"])
        d.polygon([(306, 56), (324, 46), (342, 56)], fill=(176, 88, 62, 255), outline=(98, 46, 32, 255))
        d.line([(316, 59), (332, 59)], fill=p["wood_m"])

        # 8. Rich Textured Garden Courtyard Soil Bed Frame (houses 6x4 raised beds x=24..286, y=82..164!)
        # Outer warm brick/timber paving + subtle translucent drop shadow + soil gravel dither
        d.rounded_rectangle([20, 82, 294, 166], radius=6, fill=p["shadow"])
        d.rounded_rectangle([18, 79, 292, 163], radius=6, fill=lerp_col(p["grass_b"], (138, 108, 72), 0.72) + (255,), outline=p["wood_d"])
        d.rounded_rectangle([21, 82, 289, 160], radius=4, fill=lerp_col(p["grass_b"], (164, 134, 88), 0.62) + (255,))
        # Subtle warm gravel courtyard dither texture so garden paths between beds look rich & tactile!
        c_hi = lerp_col(p["grass_b"], (214, 186, 132), 0.52) + (110,)
        c_sh = lerp_col(p["grass_b"], (78, 58, 34), 0.55) + (95,)
        for i in range(140):
            px_ = rng.randint(24, 286)
            py_ = rng.randint(84, 158)
            d.point((px_, py_), fill=c_hi if i % 2 == 0 else c_sh)

        # 9. Cobblestone Village Path on Right Leading to Lake & General Store (x=298..378)
        for sx, sy, sw, sh in ((304, 98, 16, 8), (322, 102, 18, 9), (344, 104, 18, 9), (364, 102, 14, 8),
                               (312, 120, 16, 9), (332, 128, 18, 9), (354, 134, 18, 9), (306, 142, 16, 9)):
            d.ellipse([sx, sy + 1, sx + sw, sy + sh + 1], fill=p["shadow"])
            d.ellipse([sx, sy, sx + sw, sy + sh], fill=(198, 188, 168, 255) if phase != "night" else (96, 102, 114, 255),
                      outline=(118, 110, 96, 255))

        # 10. Garden Lantern Post (casts warm light at Dusk/Night!) at x=298, y=54..84
        d.rectangle([297, 56, 300, 84], fill=p["wood_d"])
        d.rectangle([294, 54, 305, 57], fill=p["wood_m"])
        l_col = (255, 240, 146, 255) if p["lantern_on"] else (216, 224, 228, 255)
        d.rectangle([301, 57, 306, 63], fill=l_col, outline=(62, 54, 46, 255))

        # 11. Clickable Village Wooden Road Signpost (Right Foreground x=326..374, y=90..150)
        d.ellipse([334, 146, 352, 152], fill=p["shadow"])
        d.rectangle([341, 90, 346, 149], fill=p["wood_m"], outline=p["wood_d"])
        # Top Arrow Sign -> Lake
        d.polygon([(318, 96), (366, 96), (373, 103), (366, 110), (318, 110)], fill=p["wood_h"], outline=p["wood_d"])
        # Bottom Arrow Sign -> Store
        d.polygon([(318, 118), (366, 118), (373, 125), (366, 132), (318, 132)], fill=p["wood_h"], outline=p["wood_d"])

        # 12. Wildflowers in foreground grass
        for fx, fy, fc in ((8, 114, (255, 226, 98)), (12, 148, (248, 146, 168)), (310, 156, (255, 240, 146)),
                           (362, 152, (164, 214, 255)), (356, 86, (255, 198, 112))):
            d.rectangle([fx, fy, fx + 2, fy + 2], fill=fc + (255,))
            d.point((fx + 1, fy + 1), fill=(255, 255, 255, 255))

        img = img.convert("RGBA")
        if p["night_tint"]:
            img = Image.alpha_composite(img, Image.new("RGBA", (W, H), p["night_tint"]))
        if p["lantern_on"]:
            img = draw_soft_radial_glow(img, 303, 61, 44, (255, 212, 108), 115)
            img = draw_soft_radial_glow(img, 15, 62, 34, (255, 206, 116), 95)

        img.resize((760, 340), Image.NEAREST).save(os.path.join(YARD_OUT, f"yard_bg_{phase}.png"), "PNG")


def gen_25d_soil_tiles():
    """Generate crisp 2.5D raised wooden-framed garden bed tiles (68x46) with deep beveled front & furrows!"""
    W, H = 68, 46

    def make_bed(top_c, ridge_c, hi_c, wet_sheen=False, locked=False):
        img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(img, "RGBA")
        if locked:
            # Mossy wildflower turf patch with rustic corner stakes & rope
            d.rounded_rectangle([4, 9, W - 2, H - 1], radius=5, fill=(32, 56, 28, 110))
            d.rounded_rectangle([3, 5, W - 3, H - 5], radius=5, fill=(104, 158, 78, 255), outline=(62, 102, 48, 255))
            d.rounded_rectangle([6, 8, W - 6, H - 8], radius=3, fill=(122, 176, 92, 255))
            for sx, sy in ((6, 7), (W - 9, 7), (6, H - 11), (W - 9, H - 11)):
                d.rectangle([sx, sy, sx + 3, sy + 5], fill=(146, 102, 62, 255), outline=(88, 56, 32, 255))
            # Cute wildflower buds & grass blades
            for fx, fy, fc in ((18, 16, (255, 232, 118, 255)), (46, 24, (255, 176, 188, 255)), (32, 14, (242, 246, 255, 255))):
                d.rectangle([fx, fy, fx + 3, fy + 3], fill=fc)
            return img

        # Drop shadow under raised bed
        d.rounded_rectangle([5, 11, W - 1, H - 1], radius=4, fill=(36, 28, 18, 105))
        # 3D Front wooden raised-bed wall (thickness = 7px!)
        d.rectangle([3, H - 11, W - 4, H - 3], fill=(134, 88, 48, 255), outline=(74, 46, 24, 255))
        d.line([(4, H - 7), (W - 5, H - 7)], fill=(104, 66, 34, 255))
        # Wooden rim frame around top soil surface
        d.rectangle([3, 5, W - 4, H - 10], fill=(182, 132, 78, 255), outline=(82, 52, 26, 255))
        # Inner furrowed soil fill + organic soil grain speckles
        d.rectangle([7, 9, W - 8, H - 14], fill=top_c)
        for fy in (13, 19, 25, 30):
            if fy < H - 15:
                d.line([(9, fy), (W - 10, fy)], fill=ridge_c, width=2)
                d.line([(10, fy - 1), (W - 11, fy - 1)], fill=hi_c)
        # Corner timber posts
        for px, py in ((2, 4), (W - 7, 4), (2, H - 13), (W - 7, H - 13)):
            d.rectangle([px, py, px + 4, py + 5], fill=(198, 148, 92, 255), outline=(76, 48, 24, 255))
        # Subtle glistening wet-soil highlights (blended opaque so zero RGBA punch-through!)
        if wet_sheen:
            sheen_c = lerp_col(top_c[:3], (216, 240, 255), 0.42) + (255,)
            sheen_d = lerp_col(top_c[:3], (152, 202, 232), 0.32) + (255,)
            for wx, wy in ((15, 12), (35, 18), (49, 12), (24, 24)):
                d.rectangle([wx, wy, wx + 4, wy + 1], fill=sheen_c)
                d.point((wx + 2, wy + 2), fill=sheen_d)
        return img

    make_bed((0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0), locked=True).save(os.path.join(YARD_OUT, "soil_locked.png"))
    make_bed((188, 140, 88, 255), (144, 98, 56, 255), (212, 164, 110, 255), False).save(os.path.join(YARD_OUT, "soil_normal_dry.png"))
    make_bed((134, 90, 52, 255), (96, 60, 32, 255), (156, 110, 68, 255), True).save(os.path.join(YARD_OUT, "soil_normal_wet.png"))
    make_bed((182, 102, 68, 255), (138, 66, 40, 255), (210, 128, 90, 255), False).save(os.path.join(YARD_OUT, "soil_red_dry.png"))
    make_bed((134, 62, 38, 255), (92, 38, 22, 255), (160, 84, 54, 255), True).save(os.path.join(YARD_OUT, "soil_red_wet.png"))
    make_bed((88, 76, 68, 255), (56, 46, 42, 255), (114, 100, 90, 255), False).save(os.path.join(YARD_OUT, "soil_black_dry.png"))
    make_bed((54, 48, 46, 255), (32, 28, 28, 255), (78, 70, 68, 255), True).save(os.path.join(YARD_OUT, "soil_black_wet.png"))


# ==============================================================================
# 2. DEDICATED FULL-WIDTH SCENIC HILL FRESHWATER LAKE (380x170 -> 760x340, 4 phases)
# ==============================================================================
def gen_lake_scenes():
    W, H = 380, 170
    rng = random.Random(9602)
    palettes = {
        "morning": dict(
            sky_t=(126, 184, 240), sky_b=(250, 214, 174), sun=(255, 246, 188),
            cloud_m=(255, 242, 230, 255), cloud_s=(218, 194, 196, 255), cloud_h=(255, 252, 246, 255),
            mtn_far=(136, 158, 188, 255), mtn_mid=(96, 146, 134, 255),
            hill_d=(72, 134, 82, 255), hill_m=(104, 168, 94, 255), hill_h=(142, 198, 112, 255),
            water_t=(92, 178, 208), water_b=(46, 118, 164), water_hi=(238, 248, 255, 170),
            shore=(212, 190, 142, 255), shore_d=(164, 142, 98, 255),
            wood_h=(196, 146, 94, 255), wood_m=(156, 110, 66, 255), wood_d=(98, 64, 36, 255),
            lantern_on=False, tint=None, reflect_col=(255, 236, 182)
        ),
        "day": dict(
            sky_t=(66, 158, 238), sky_b=(178, 224, 252), sun=(255, 244, 140),
            cloud_m=(252, 254, 255, 255), cloud_s=(196, 220, 240, 255), cloud_h=(255, 255, 255, 255),
            mtn_far=(118, 160, 198, 255), mtn_mid=(84, 146, 134, 255),
            hill_d=(64, 138, 76, 255), hill_m=(98, 176, 88, 255), hill_h=(142, 208, 108, 255),
            water_t=(72, 178, 218), water_b=(34, 112, 168), water_hi=(236, 250, 255, 185),
            shore=(218, 196, 144, 255), shore_d=(168, 144, 98, 255),
            wood_h=(202, 150, 94, 255), wood_m=(160, 112, 66, 255), wood_d=(100, 66, 36, 255),
            lantern_on=False, tint=None, reflect_col=(255, 248, 196)
        ),
        "dusk": dict(
            sky_t=(84, 68, 132), sky_b=(248, 142, 88), sun=(255, 178, 78),
            cloud_m=(248, 164, 122, 255), cloud_s=(154, 92, 112, 255), cloud_h=(255, 216, 148, 255),
            mtn_far=(102, 84, 126, 255), mtn_mid=(82, 88, 102, 255),
            hill_d=(64, 88, 66, 255), hill_m=(98, 116, 68, 255), hill_h=(148, 140, 76, 255),
            water_t=(174, 116, 122), water_b=(54, 72, 114), water_hi=(255, 196, 128, 175),
            shore=(176, 136, 102, 255), shore_d=(128, 92, 68, 255),
            wood_h=(172, 114, 72, 255), wood_m=(132, 84, 52, 255), wood_d=(82, 48, 30, 255),
            lantern_on=True, tint=(242, 118, 56, 22), reflect_col=(255, 184, 92)
        ),
        "night": dict(
            sky_t=(12, 20, 46), sky_b=(34, 50, 88), sun=(248, 244, 204),
            cloud_m=(48, 64, 104, 210), cloud_s=(28, 40, 72, 210), cloud_h=(82, 100, 142, 210),
            mtn_far=(26, 40, 70, 255), mtn_mid=(24, 44, 64, 255),
            hill_d=(22, 48, 52, 255), hill_m=(34, 66, 64, 255), hill_h=(50, 88, 78, 255),
            water_t=(28, 56, 94), water_b=(14, 30, 58), water_hi=(164, 208, 244, 135),
            shore=(92, 94, 88, 255), shore_d=(62, 64, 64, 255),
            wood_h=(106, 82, 60, 255), wood_m=(78, 58, 42, 255), wood_d=(46, 34, 24, 255),
            lantern_on=True, tint=(14, 24, 54, 44), reflect_col=(236, 236, 196)
        ),
    }

    for phase, p in palettes.items():
        img = Image.new("RGB", (W, H), (0, 0, 0))
        d = ImageDraw.Draw(img, "RGBA")

        # 1. Atmospheric Sky
        draw_gradient(d, 0, 0, W, 68, p["sky_t"], p["sky_b"])
        sun_x = 278 if phase != "morning" else 112
        sun_y = 22 if phase == "day" else (34 if phase == "morning" else (42 if phase == "dusk" else 18))
        if phase == "night":
            for sx, sy in ((28, 12), (76, 19), (124, 8), (168, 21), (218, 11), (318, 14), (352, 24), (244, 28)):
                d.point((sx, sy), fill=(255, 252, 224, 255))
            d.ellipse([sun_x - 9, sun_y - 9, sun_x + 9, sun_y + 9], fill=p["sun"] + (255,))
            d.ellipse([sun_x - 3, sun_y - 10, sun_x + 11, sun_y + 4], fill=p["sky_t"] + (255,))
        else:
            d.ellipse([sun_x - 11, sun_y - 11, sun_x + 11, sun_y + 11], fill=p["sun"] + (255,))

        draw_cloud(d, 86, 20, 50, 12, p["cloud_m"], p["cloud_s"], p["cloud_h"])
        draw_cloud(d, 204, 15, 58, 13, p["cloud_m"], p["cloud_s"], p["cloud_h"])
        draw_cloud(d, 332, 25, 44, 11, p["cloud_m"], p["cloud_s"], p["cloud_h"])

        # 2. Towering Layered Valley Mountains + Organic Mossy Cliff Waterfall!
        pts_far = [(0, 74)] + [(x, 44 - int(math.sin(x * 0.02 + 0.5) * 14 + math.cos(x * 0.045) * 6)) for x in range(0, W + 4, 4)] + [(W, 74)]
        d.polygon(pts_far, fill=p["mtn_far"])
        pts_mid = [(0, 82)] + [(x, 58 - int(math.sin(x * 0.026 + 2.2) * 10 + math.sin(x * 0.06) * 4)) for x in range(0, W + 4, 4)] + [(W, 82)]
        d.polygon(pts_mid, fill=p["mtn_mid"])

        # Far shore wooded hill bank (y=68..84)
        bank = [(0, 86)] + [(x, 73 - int(math.sin(x * 0.025) * 4)) for x in range(0, W + 4, 4)] + [(W, 86)]
        d.polygon(bank, fill=p["hill_d"])
        # Organic rocky cliff & cascading freshwater mountain waterfall (x=286..316, y=54..80)!
        cliff_c = (78, 86, 92, 255) if phase != "night" else (34, 44, 58, 255)
        cliff_d = (52, 58, 66, 255) if phase != "night" else (22, 30, 44, 255)
        d.polygon([(284, 78), (292, 56), (312, 55), (320, 78)], fill=cliff_c)
        d.polygon([(284, 78), (290, 62), (298, 78)], fill=cliff_d)
        wf_c = lerp_col(p["water_t"], (236, 250, 255), 0.52) + (230,)
        d.polygon([(297, 56), (306, 56), (309, 78), (295, 78)], fill=wf_c)
        for wy in range(58, 77, 3):
            ox = (wy % 2)
            d.line([(298 + ox, wy), (305, wy)], fill=(255, 255, 255, 190))
        d.ellipse([288, 75, 316, 82], fill=(238, 250, 255, 165))

        for tx, ty, sc in ((128, 73, 0.72), (154, 72, 0.84), (218, 73, 0.76), (252, 72, 0.86), (336, 71, 0.96), (364, 73, 0.88)):
            draw_pine_tree(d, tx, ty, sc, p["hill_d"], p["hill_m"], p["hill_h"], p["wood_d"], (18, 36, 26, 95))

        # 3. Wide Shimmering Multi-Depth Freshwater Lake (y=78..170)
        draw_gradient(d, 0, 78, W, H, p["water_t"], p["water_b"])

        # Smooth horizontal wavy water reflections of far wooded hillside (real alpha-blended!)
        for ry in range(79, 95):
            t_r = (ry - 79) / 16.0
            alpha = int(85 * (1.0 - t_r))
            for rx in range(114, W - 4, 14):
                wob = int(math.sin(ry * 0.9 + rx * 0.15) * 3)
                d.line([(rx + wob, ry), (rx + 10 + wob, ry)], fill=p["hill_d"][:3] + (alpha,))

        # Soft tapered Sun / Moon / Sunset Shimmer Column dancing across the lake!
        for wy in range(84, 162, 3):
            t_s = (wy - 84) / 78.0
            half_w = int(3 + t_s * 14 * (0.65 + 0.35 * math.sin(wy * 0.7)))
            ox = int(math.sin(wy * 0.42) * 3)
            al = int(125 * (1.0 - t_s * 0.45))
            d.line([(sun_x - half_w + ox, wy), (sun_x + half_w + ox, wy)], fill=p["reflect_col"] + (al,))

        # Crisp translucent water ripple highlights across lake
        for _ in range(34):
            rx = rng.randint(120, W - 18)
            ry = rng.randint(86, H - 6)
            rw = rng.randint(8, 20)
            d.line([(rx, ry), (rx + rw, ry)], fill=p["water_hi"][:3] + (105,))

        # 4. Left Lush Grassy & Pebbled Shoreline Bank (curves gracefully down the left side!)
        shore_poly = [(0, 62), (94, 62), (118, 76), (114, 96), (96, 118), (74, 144), (58, 170), (0, 170)]
        d.polygon(shore_poly, fill=p["shore"])
        grass_poly = [(0, 60), (88, 60), (108, 74), (104, 92), (84, 114), (62, 140), (46, 170), (0, 170)]
        d.polygon(grass_poly, fill=p["hill_m"])
        # Inner shoreline pebble shadow + foam edge
        for i in range(len(shore_poly) - 2):
            x1, y1 = shore_poly[i + 1]
            x2, y2 = shore_poly[i + 2]
            d.line([(x1 + 1, y1), (x2 + 1, y2)], fill=p["water_hi"], width=2)
        # Trees & bushes framing the left riverbank
        draw_oak_tree(d, 26, 74, 1.15, p["hill_d"], p["hill_m"], p["hill_h"], p["wood_d"], (26, 48, 32, 100))
        draw_pine_tree(d, 74, 68, 0.92, p["hill_d"], p["hill_m"], p["hill_h"], p["wood_d"], (26, 48, 32, 100))

        # 5. Mossy Lakeside Boulders + Floating Emerald Lotus Pads & Pink Blossoms!
        for bx, by, bw, bh in ((96, 86, 16, 9), (336, 146, 20, 11)):
            d.ellipse([bx, by + bh - 2, bx + bw, by + bh + 4], fill=(22, 48, 64, 110))
            d.ellipse([bx, by, bx + bw, by + bh], fill=(128, 134, 136, 255) if phase != "night" else (58, 68, 82, 255),
                      outline=(64, 68, 74, 255))
            d.ellipse([bx + 3, by + 1, bx + bw - 5, by + bh // 2], fill=(166, 172, 170, 200) if phase != "night" else (84, 94, 108, 180))

        for lx, ly, lr, bloom in ((146, 148, 9, True), (162, 154, 7, False), (322, 98, 8, True), (344, 106, 7, False), (288, 152, 8, False)):
            d.ellipse([lx - lr, ly - lr // 2 + 2, lx + lr, ly + lr // 2 + 2], fill=(18, 48, 52, 110))
            d.ellipse([lx - lr, ly - lr // 2, lx + lr, ly + lr // 2], fill=(64, 144, 74, 255), outline=(36, 86, 46, 255))
            d.line([(lx, ly), (lx + lr, ly - 1)], fill=p["water_t"] + (255,))
            if bloom:
                d.ellipse([lx - 3, ly - 5, lx + 3, ly], fill=(248, 164, 188, 255))
                d.point((lx, ly - 3), fill=(255, 236, 132, 255))

        # Swaying shoreline cattails & reeds
        for rx, ry in ((52, 152), (58, 146), (64, 156), (356, 128), (362, 122), (368, 132)):
            d.line([(rx, ry + 12), (rx - 2, ry - 4)], fill=(66, 122, 58, 255), width=2)
            d.rectangle([rx - 3, ry - 6, rx - 1, ry], fill=(116, 68, 42, 255))

        # 6. Perspective Wooden Fishing Pier Extending Gracefully Over the Lake (x=54..152, y=102..126)
        # Underwater piling reflections + white waterlines
        for px in (64, 92, 120, 144):
            d.rectangle([px, 122, px + 5, 142], fill=(22, 44, 62, 115))  # underwater reflection
            d.rectangle([px, 118, px + 5, 130], fill=p["wood_d"])
            d.line([(px - 3, 130), (px + 8, 130)], fill=p["water_hi"])
        # Pier thick side fascia beam
        d.rectangle([54, 116, 152, 122], fill=p["wood_d"])
        # Individual shaded deck planks (perspective bevel!)
        d.rectangle([54, 102, 152, 117], fill=p["wood_m"], outline=p["wood_d"])
        for px in range(58, 150, 8):
            d.line([(px, 103), (px, 116)], fill=p["wood_d"])
            d.line([(px + 1, 103), (px + 1, 115)], fill=p["wood_h"])
            d.point((px + 3, 105), fill=(72, 48, 28, 255))
            d.point((px + 3, 114), fill=(72, 48, 28, 255))

        # Wooden tackle crate resting on pier left
        d.rectangle([58, 95, 72, 105], fill=p["wood_h"], outline=p["wood_d"])
        d.line([(59, 99), (71, 99)], fill=p["wood_d"])

        # Curved Iron Pier Lantern Post (x=76, y=68..106) — glows warmly at Dusk/Night!
        d.rectangle([75, 70, 78, 106], fill=(64, 64, 70, 255))
        d.line([(76, 70), (88, 70)], fill=(64, 64, 70, 255), width=2)
        d.line([(87, 70), (87, 75)], fill=(64, 64, 70, 255))
        lan_c = (255, 242, 148, 255) if p["lantern_on"] else (218, 228, 232, 255)
        d.rectangle([83, 75, 91, 84], fill=lan_c, outline=(52, 50, 56, 255))

        # 7. Left Bank Return Signpost (x=10..50, y=96..132)
        d.rectangle([26, 98, 30, 134], fill=p["wood_m"], outline=p["wood_d"])
        d.polygon([(8, 104), (14, 99), (48, 99), (48, 109), (14, 109)], fill=p["wood_h"], outline=p["wood_d"])

        img = img.convert("RGBA")
        if p["tint"]:
            img = Image.alpha_composite(img, Image.new("RGBA", (W, H), p["tint"]))
        if p["lantern_on"]:
            # Warm lantern aura on pier + shimmering reflection pool on the dark water below!
            img = draw_soft_radial_glow(img, 87, 80, 48, (255, 214, 106), 135)
            img = draw_soft_radial_glow(img, 102, 132, 34, (255, 198, 92), 75)

        img.resize((760, 340), Image.NEAREST).save(os.path.join(LAKE_OUT, f"lake_bg_{phase}.png"), "PNG")


# ==============================================================================
# 3. UPGRADED OUTDOOR VILLAGE GENERAL STORE PORCH (380x110 -> 760x220, 4 phases)
# ==============================================================================
def gen_outdoor_store_scenes():
    W, H = 380, 110
    palettes = {
        "morning": dict(sky_t=(138, 194, 242), sky_b=(248, 214, 174), sun=(255, 244, 176),
                        wall=(226, 198, 158), wood_h=(194, 144, 92), wood_m=(156, 108, 64), wood_d=(98, 64, 36),
                        awn_a=(206, 94, 68), awn_b=(246, 236, 214), lamp=False, tint=None),
        "day": dict(sky_t=(76, 166, 240), sky_b=(182, 226, 252), sun=(255, 244, 140),
                    wall=(234, 206, 166), wood_h=(202, 150, 96), wood_m=(162, 112, 66), wood_d=(102, 66, 38),
                    awn_a=(214, 96, 68), awn_b=(252, 244, 224), lamp=False, tint=None),
        "dusk": dict(sky_t=(92, 74, 134), sky_b=(248, 144, 92), sun=(255, 184, 82),
                     wall=(192, 152, 122), wood_h=(168, 112, 70), wood_m=(132, 84, 52), wood_d=(82, 48, 30),
                     awn_a=(186, 78, 58), awn_b=(232, 202, 172), lamp=True, tint=(240, 126, 64, 26)),
        "night": dict(sky_t=(14, 22, 48), sky_b=(36, 54, 92), sun=(248, 244, 204),
                      wall=(116, 98, 86), wood_h=(112, 82, 56), wood_m=(82, 58, 40), wood_d=(48, 34, 24),
                      awn_a=(124, 56, 48), awn_b=(162, 152, 142), lamp=True, tint=(18, 28, 62, 58)),
    }

    for phase, p in palettes.items():
        img = Image.new("RGB", (W, H), (0, 0, 0))
        d = ImageDraw.Draw(img, "RGBA")

        # Outdoor village sky visible on left & right open porch sides (extended smoothly to y=76)!
        draw_gradient(d, 0, 0, W, 76, p["sky_t"], p["sky_b"])
        if phase == "night":
            for sx, sy in ((18, 12), (46, 18), (336, 14), (362, 22)):
                d.point((sx, sy), fill=(255, 252, 220, 255))
            d.ellipse([338, 10, 352, 24], fill=p["sun"] + (255,))
        else:
            d.ellipse([332, 14, 348, 30], fill=p["sun"] + (255,))
        # Distant green village hillside & pine trees framing the outdoor storefront!
        hill_c = (44, 76, 62, 255) if phase == "night" else ((104, 134, 74, 255) if phase == "dusk" else (106, 176, 90, 255))
        hill_d = (28, 52, 46, 255) if phase == "night" else ((74, 102, 56, 255) if phase == "dusk" else (74, 142, 66, 255))
        hill_h = (62, 98, 78, 255) if phase == "night" else ((136, 152, 82, 255) if phase == "dusk" else (140, 204, 106, 255))
        d.polygon([(0, 62), (28, 50), (68, 56), (320, 54), (356, 46), (W, 56), (W, 110), (0, 110)], fill=hill_c)
        draw_pine_tree(d, 22, 66, 0.9, hill_d, hill_c, hill_h, p["wood_d"] + (255,), (24, 36, 24, 80))
        draw_pine_tree(d, 358, 64, 0.95, hill_d, hill_c, hill_h, p["wood_d"] + (255,), (24, 36, 24, 80))

        # Outdoor Village General Store Open Timber Structure (x=54..326, y=14..94)
        d.rectangle([58, 22, 322, 82], fill=p["wall"] + (255,), outline=p["wood_d"] + (255,))
        for py in range(28, 82, 8):
            d.line([(59, py), (321, py)], fill=lerp_col(p["wall"], p["wood_d"], 0.22) + (255,))

        # Striped Fabric Porch Awning (classic outdoor village market feel!)
        for i in range(17):
            ax = 46 + i * 17
            col = p["awn_a"] if i % 2 == 0 else p["awn_b"]
            d.polygon([(ax, 8), (ax + 17, 8), (ax + 17, 25), (ax, 25)], fill=col + (255,))
            d.ellipse([ax, 21, ax + 17, 29], fill=col + (255,))
        d.line([(46, 8), (335, 8)], fill=p["wood_d"] + (255,), width=2)
        # Cast awning shadow
        d.rectangle([58, 26, 322, 31], fill=(38, 26, 18, 70))

        # Left scenic store shelf (colorful seed packets & spice jars)
        d.rectangle([72, 34, 146, 74], fill=p["wood_m"] + (255,), outline=p["wood_d"] + (255,))
        for sy in (46, 58):
            d.rectangle([74, sy, 144, sy + 2], fill=p["wood_d"] + (255,))
        jar_cols = [(224, 92, 68), (112, 188, 92), (242, 196, 68), (108, 168, 224), (186, 116, 206)]
        for row_y in (37, 49, 61):
            for idx, jx in enumerate(range(78, 138, 12)):
                d.rectangle([jx, row_y, jx + 8, row_y + 8], fill=jar_cols[(idx + row_y) % 5] + (255,), outline=p["wood_d"] + (255,))

        # Right Fishing Rod & Tackle Pegboard
        d.rectangle([232, 34, 310, 72], fill=p["wood_h"] + (255,), outline=p["wood_d"] + (255,))
        d.line([(240, 44), (302, 42)], fill=(142, 98, 52, 255), width=2)
        d.line([(240, 52), (302, 50)], fill=(66, 94, 132, 255), width=2)
        d.line([(240, 60), (302, 58)], fill=(196, 68, 46, 255), width=2)
        # Wooden signboard above Uncle Lin
        d.rectangle([162, 28, 218, 39], fill=p["wood_d"] + (255,), outline=(238, 194, 92, 255))

        # Front Wooden Porch Counter + Fresh Veggie Crates on Outer Porch!
        d.rectangle([48, 72, 332, 108], fill=p["wood_m"] + (255,), outline=p["wood_d"] + (255,))
        d.rectangle([44, 68, 336, 75], fill=p["wood_h"] + (255,), outline=p["wood_d"] + (255,))
        for cx in range(58, 326, 28):
            d.rectangle([cx, 79, cx + 22, 102], fill=p["wood_d"] + (255,))
            d.rectangle([cx + 2, 81, cx + 20, 100], fill=p["wood_m"] + (255,))
        # Veggie baskets outside left porch
        d.rectangle([10, 78, 42, 102], fill=p["wood_h"] + (255,), outline=p["wood_d"] + (255,))
        for vx, vy, vc in ((14, 72, (236, 126, 46)), (22, 70, (104, 192, 86)), (30, 72, (226, 72, 58))):
            d.ellipse([vx, vy, vx + 9, vy + 9], fill=vc + (255,), outline=p["wood_d"] + (255,))
        # Fishing creel outside right porch
        d.rectangle([338, 78, 370, 102], fill=p["wood_h"] + (255,), outline=p["wood_d"] + (255,))

        # Hanging Porch Lanterns
        for lx in (96, 190, 284):
            d.line([(lx, 26), (lx, 31)], fill=p["wood_d"] + (255,))
            bulb = (255, 242, 146, 255) if p["lamp"] else (228, 224, 206, 255)
            d.ellipse([lx - 4, 30, lx + 4, 37], fill=bulb, outline=p["wood_d"] + (255,))

        img = img.convert("RGBA")
        if p["tint"]:
            img = Image.alpha_composite(img, Image.new("RGBA", (W, H), p["tint"]))
        if p["lamp"]:
            for lx in (96, 190, 284):
                img = draw_soft_radial_glow(img, lx, 36, 44, (255, 212, 106), 95)

        img.resize((760, 220), Image.NEAREST).save(os.path.join(STORE_OUT, f"store_bg_{phase}.png"), "PNG")


# ==============================================================================
# 4. DEDICATED MULTI-FRAME PET ACTION SPRITES (179x200 native pixel grid!)
#    Derived directly from REAL Assets/pixel/character.png so it's 100% the SAME pet
#    AND native 179x220 headwear aligns pixel-perfectly on its head!
# ==============================================================================
def gen_dedicated_pet_actions():
    base_idle = Image.open(os.path.join(ROOT, "Assets", "pixel", "character.png")).convert("RGBA")
    walk_frames = [
        Image.open(os.path.join(ROOT, "Assets", "pixel", "anim", f"walk_0{i}.png")).convert("RGBA")
        for i in range(4)
    ]

    def add_ground_shadow(canvas: Image.Image, cx=92, cy=193, rx=46, ry=7):
        sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        sd = ImageDraw.Draw(sh)
        sd.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(24, 30, 24, 92))
        return Image.alpha_composite(sh, canvas)

    def pose_body(src: Image.Image, angle_deg=0.0, dx=0, dy=0, sx=1.0, sy=1.0):
        # Transform around pet's foot pivot (90, 192) keeping crisp nearest-neighbor pixels!
        nw = max(1, int(round(src.width * sx)))
        nh = max(1, int(round(src.height * sy)))
        scaled = src.resize((nw, nh), Image.NEAREST)
        tmp = Image.new("RGBA", (179, 200), (0, 0, 0, 0))
        ox = int(round(90 - 90 * sx)) + dx
        oy = int(round(192 - 192 * sy)) + dy
        tmp.paste(scaled, (ox, oy), scaled)
        if abs(angle_deg) > 0.1:
            tmp = tmp.rotate(angle_deg, resample=Image.NEAREST, center=(90, 188))
        return tmp

    def with_happy_eyes(src: Image.Image) -> Image.Image:
        # Paint directly onto base character eye bounds BEFORE pose rotation/translation!
        # Measured exact eye green patches: left (66..81, 54..65), right (90..97, 54..65)
        out = src.copy()
        d = ImageDraw.Draw(out, "RGBA")
        # Left happy ^ arc
        d.rectangle([66, 54, 81, 65], fill=(244, 206, 86, 255))
        d.line([(68, 62), (73, 56), (79, 62)], fill=(44, 32, 22, 255), width=2)
        d.rectangle([67, 64, 73, 66], fill=(244, 152, 164, 255)) # cute blush
        # Right happy ^ arc
        d.rectangle([90, 54, 97, 65], fill=(244, 206, 86, 255))
        d.line([(90, 62), (94, 56), (97, 61)], fill=(44, 32, 22, 255), width=2)
        return out

    def with_strain_eyes(src: Image.Image) -> Image.Image:
        # Determined > < pulling expression painted directly on base eye bounds BEFORE pose!
        out = src.copy()
        d = ImageDraw.Draw(out, "RGBA")
        d.rectangle([66, 54, 81, 65], fill=(244, 206, 86, 255))
        d.line([(69, 56), (77, 60), (69, 64)], fill=(44, 32, 22, 255), width=2)
        d.rectangle([90, 54, 97, 65], fill=(244, 206, 86, 255))
        d.line([(96, 56), (91, 60), (96, 64)], fill=(44, 32, 22, 255), width=2)
        # Cute pixel sweat droplet on temple
        d.ellipse([48, 52, 55, 62], fill=(138, 218, 255, 255), outline=(42, 76, 118, 255))
        return out

    base_happy = with_happy_eyes(base_idle)
    base_strain = with_strain_eyes(base_idle)

    def draw_garden_hoe(d: ImageDraw.ImageDraw, hand_x, hand_y, angle_deg):
        rad = math.radians(angle_deg)
        ca, sa = math.cos(rad), math.sin(rad)
        def pt(lx, ly):
            return (int(hand_x + lx * ca - ly * sa), int(hand_y + lx * sa + ly * ca))
        # Wooden handle
        p0, p1 = pt(-14, 0), pt(44, 0)
        d.line([p0, p1], fill=(72, 44, 22, 255), width=7)
        d.line([p0, p1], fill=(166, 112, 62, 255), width=4)
        # Iron hoe blade at tip
        b0, b1 = pt(40, -2), pt(44, 20)
        d.line([b0, b1], fill=(42, 46, 52, 255), width=9)
        d.line([b0, b1], fill=(154, 166, 178, 255), width=5)

    def draw_watering_can(d: ImageDraw.ImageDraw, x, y, tilt_frame):
        # Cute bright-cyan pixel watering can + streaming droplets!
        drop = (0, 2, 4, 2)[tilt_frame]
        d.rounded_rectangle([x, y + drop, x + 28, y + 22 + drop], radius=3, fill=(92, 186, 224, 255), outline=(36, 78, 106, 255), width=2)
        d.rectangle([x + 4, y + 4 + drop, x + 16, y + 9 + drop], fill=(166, 228, 248, 255))
        # Handle
        d.arc([x - 10, y + 2 + drop, x + 6, y + 18 + drop], 90, 270, fill=(36, 78, 106, 255), width=3)
        # Spout pointing right-down
        d.line([(x + 26, y + 16 + drop), (x + 44, y + 6 + drop * 2)], fill=(36, 78, 106, 255), width=6)
        d.line([(x + 26, y + 16 + drop), (x + 44, y + 6 + drop * 2)], fill=(124, 208, 238, 255), width=3)
        d.ellipse([x + 41, y + 2 + drop * 2, x + 49, y + 10 + drop * 2], fill=(232, 204, 104, 255), outline=(92, 70, 26, 255))
        # Animated pouring water arc droplets!
        for i in range(4):
            wx = x + 48 + i * 6 + (tilt_frame % 2) * 2
            wy = y + 12 + i * 7 + drop * 2
            d.ellipse([wx, wy, wx + 4, wy + 5], fill=(116, 212, 255, 255))

    def draw_harvest_basket(d: ImageDraw.ImageDraw, x, y):
        # Woven wicker basket overflowing with crisp green leaves & bright carrot/tomato!
        d.chord([x, y, x + 36, y + 28], 0, 180, fill=(186, 134, 72, 255), outline=(88, 56, 28, 255), width=2)
        d.line([(x + 4, y + 18), (x + 32, y + 18)], fill=(128, 86, 42, 255), width=2)
        d.ellipse([x + 4, y + 4, x + 16, y + 16], fill=(104, 194, 88, 255), outline=(44, 96, 42, 255))
        d.ellipse([x + 14, y + 2, x + 26, y + 14], fill=(238, 92, 68, 255), outline=(112, 42, 32, 255))
        d.ellipse([x + 22, y + 5, x + 33, y + 15], fill=(246, 168, 56, 255), outline=(118, 74, 24, 255))

    def draw_chef_apron_and_toque(d: ImageDraw.ImageDraw, dx=0, dy=0):
        # Crisp white pixel apron around belly + red neckerchief (keeps top of head free for user headwear!)
        d.polygon([(70 + dx, 104 + dy), (116 + dx, 104 + dy), (122 + dx, 152 + dy), (66 + dx, 152 + dy)],
                  fill=(248, 248, 244, 255), outline=(104, 108, 118, 255))
        d.rectangle([82 + dx, 124 + dy, 104 + dx, 138 + dy], fill=(232, 236, 242, 255), outline=(146, 152, 162, 255))
        # Red chef scarf collar
        d.polygon([(68 + dx, 94 + dy), (108 + dx, 94 + dy), (94 + dx, 108 + dy)], fill=(224, 68, 54, 255), outline=(112, 32, 26, 255))

    # --- 1. FARMING ACTIONS (16 frames) ---
    for i in range(4):
        # farm_walk_0..3: actual pixel walk frame + cute side harvest pouch + shadow
        f = add_ground_shadow(walk_frames[i].copy())
        d = ImageDraw.Draw(f)
        by = 128 + (0, -3, 0, -2)[i]
        d.rounded_rectangle([42, by, 66, by + 22], radius=4, fill=(186, 136, 74, 255), outline=(88, 56, 28, 255), width=2)
        d.ellipse([46, by - 6, 62, by + 5], fill=(104, 192, 88, 255), outline=(46, 94, 42, 255))
        f.save(os.path.join(ACT_OUT, f"farm_walk_{i}.png"))

        # farm_dig_0..3: leaning & swinging wooden garden hoe into soil!
        ang = (6.0, 12.0, -9.0, -4.0)[i]
        dy = (0, -3, 3, 1)[i]
        hoe_ang = (-52.0, -74.0, 28.0, 12.0)[i]
        f = add_ground_shadow(pose_body(base_idle, angle_deg=ang, dy=dy, sy=(1.0, 1.03, 0.94, 0.98)[i]))
        d = ImageDraw.Draw(f)
        draw_garden_hoe(d, 126, 106 + dy, hoe_ang)
        f.save(os.path.join(ACT_OUT, f"farm_dig_{i}.png"))

        # farm_water_0..3: leaning forward pouring from cyan watering can!
        f = add_ground_shadow(pose_body(base_idle, angle_deg=(-5.0, -9.0, -10.0, -6.0)[i], dx=4, dy=2))
        d = ImageDraw.Draw(f)
        draw_watering_can(d, 114, 104, i)
        f.save(os.path.join(ACT_OUT, f"farm_water_{i}.png"))

        # farm_harvest_0..3: joyful harvest bounce holding fresh veggie basket!
        dy = (4, -6, -12, -4)[i]
        f = add_ground_shadow(pose_body(base_happy, angle_deg=(0, 3, -3, 0)[i], dy=dy, sy=(0.94, 1.04, 1.06, 1.0)[i]))
        d = ImageDraw.Draw(f, "RGBA")
        draw_harvest_basket(d, 112, 92 + dy)
        f.save(os.path.join(ACT_OUT, f"farm_harvest_{i}.png"))

    # --- 2. FISHING ACTIONS (16 frames) ---
    for i in range(4):
        # fish_cast_0..3: wind-up lean back -> whip forward casting posture!
        ang = (14.0, 18.0, -12.0, -4.0)[i]
        dx = (-6, -8, 8, 3)[i]
        f = add_ground_shadow(pose_body(base_idle, angle_deg=ang, dx=dx, sy=(1.02, 1.04, 0.96, 1.0)[i]))
        f.save(os.path.join(ACT_OUT, f"fish_cast_{i}.png"))

        # fish_idle_0..3: serene lakeside breathing stance with gentle head nod!
        sy = (1.0, 1.015, 1.025, 1.01)[i]
        f = add_ground_shadow(pose_body(base_idle, angle_deg=(-1.0, 0.5, 1.5, 0.0)[i], sy=sy))
        f.save(os.path.join(ACT_OUT, f"fish_idle_{i}.png"))

        # fish_fight_0..3: bracing back pulling hard with strained > < eyes & sweat drop!
        ang = (10.0, 16.0, 12.0, 18.0)[i]
        dx = (-6, -10, -7, -11)[i]
        f = add_ground_shadow(pose_body(base_strain, angle_deg=ang, dx=dx, sy=0.96))
        f.save(os.path.join(ACT_OUT, f"fish_fight_{i}.png"))

        # fish_cheer_0..3: ecstatic leap & joyous eyes ^ ^ celebrating big river catch!
        dy = (2, -8, -14, -5)[i]
        f = add_ground_shadow(pose_body(base_happy, angle_deg=(0, -4, 4, 0)[i], dy=dy, sy=(0.95, 1.05, 1.07, 1.0)[i]))
        f.save(os.path.join(ACT_OUT, f"fish_cheer_{i}.png"))

    # --- 3. INDOOR COOKING ACTIONS (8 frames) ---
    for i in range(4):
        # cook_chop_0..3: chef apron + energetic rhythmic chopping motion!
        dy = (0, -3, 2, -1)[i]
        ang = (2.0, 5.0, -4.0, 0.0)[i]
        f = add_ground_shadow(pose_body(base_idle, angle_deg=ang, dy=dy))
        d = ImageDraw.Draw(f, "RGBA")
        draw_chef_apron_and_toque(d, 0, dy)
        # Pixel kitchen cleaver held in paw!
        ky = 96 + (0, -10, 6, -4)[i]
        d.rectangle([126, ky, 150, ky + 13], fill=(214, 224, 234, 255), outline=(54, 60, 68, 255), width=2)
        d.rectangle([114, ky + 4, 127, ky + 10], fill=(134, 86, 48, 255), outline=(62, 38, 20, 255))
        f.save(os.path.join(ACT_OUT, f"cook_chop_{i}.png"))

        # cook_wok_0..3: chef apron + sizzling spatula wok-tossing!
        dy = (0, -4, -7, -2)[i]
        f = add_ground_shadow(pose_body(base_happy, angle_deg=(-3.0, -6.0, 4.0, 0.0)[i], dy=dy))
        d = ImageDraw.Draw(f, "RGBA")
        draw_chef_apron_and_toque(d, 0, dy)
        # Wooden spatula raised in paw
        d.line([(122, 114 + dy), (154, 88 + dy * 2)], fill=(96, 60, 32, 255), width=5)
        d.rounded_rectangle([146, 78 + dy * 2, 162, 92 + dy * 2], radius=2, fill=(196, 148, 88, 255), outline=(92, 58, 30, 255))
        f.save(os.path.join(ACT_OUT, f"cook_wok_{i}.png"))


# ==============================================================================
# 5. ORIGINAL WARM CEDAR-WOOD TACKLE BOX SLOT WATERMARKS (Zero Minecraft Look!)
# ==============================================================================
def gen_original_tackle_slot_icons():
    SIL = (176, 148, 108, 220)
    EDGE = (132, 104, 68, 235)
    HI = (206, 180, 140, 220)

    def mk(fn, name):
        img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
        fn(ImageDraw.Draw(img))
        img.save(os.path.join(FISH_OUT, name), "PNG")

    # Straw hat / headwear emblem
    mk(lambda d: (d.ellipse([4, 17, 27, 24], fill=SIL, outline=EDGE),
                  d.chord([8, 8, 23, 21], 180, 360, fill=HI, outline=EDGE),
                  d.line([(9, 17), (22, 17)], fill=EDGE, width=2)), "tackle_slot_head.png")
    # Fishing rod emblem
    mk(lambda d: (d.line([(7, 25), (24, 7)], fill=EDGE, width=4),
                  d.line([(8, 24), (23, 8)], fill=HI, width=2),
                  d.line([(24, 7), (24, 18)], fill=EDGE, width=2),
                  d.ellipse([21, 18, 27, 24], fill=SIL, outline=EDGE)), "tackle_slot_rod.png")
    # Float / bobber emblem
    mk(lambda d: (d.line([(16, 4), (16, 27)], fill=EDGE, width=2),
                  d.ellipse([10, 10, 22, 22], fill=SIL, outline=EDGE),
                  d.chord([10, 10, 22, 22], 180, 360, fill=HI, outline=EDGE)), "tackle_slot_line.png")
    # Woven bamboo creel emblem
    mk(lambda d: (d.rounded_rectangle([7, 10, 25, 25], radius=4, fill=SIL, outline=EDGE),
                  d.rectangle([11, 6, 21, 10], fill=HI, outline=EDGE),
                  d.line([(8, 15), (24, 15)], fill=EDGE),
                  d.line([(8, 20), (24, 20)], fill=EDGE)), "tackle_slot_aux.png")
    # Bait pouch emblem
    mk(lambda d: (d.ellipse([8, 11, 24, 26], fill=SIL, outline=EDGE),
                  d.polygon([(11, 6), (21, 6), (18, 12), (14, 12)], fill=HI, outline=EDGE),
                  d.line([(12, 12), (20, 12)], fill=EDGE, width=2)), "tackle_slot_bait.png")


if __name__ == "__main__":
    gen_garden_scenes()
    gen_25d_soil_tiles()
    gen_lake_scenes()
    gen_outdoor_store_scenes()
    gen_dedicated_pet_actions()
    gen_original_tackle_slot_icons()
    print("v0.96.0 art overhaul complete!")
    print("  lake:", len(os.listdir(LAKE_OUT)), "files")
    print("  pet_actions:", len(os.listdir(ACT_OUT)), "files")
