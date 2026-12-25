"""DeskPet 表情/角色贴图高精度抠图与画布归一化工具（P0 升级版）。

特性：
1. 若本机已安装 rembg（推荐 `pip install rembg onnxruntime`），自动优先使用二次元/卡通专用模型 `isnet-anime` 语义抠图；
2. 若未安装 rembg，自动降级为“洪泛抠背景 + 距离变换边缘去白边 + 地面阴影剥离 + 最大连通域锁定”增强管线；
3. 支持对已有透明通道的 PNG 做二次精修（去白边、去孤立碎渣、去脚底投影、色彩去污与平滑抗锯齿）；
4. 统一输出固定画布尺寸（默认 179x200）与底部居中锚点，确保与 MainWindow.xaml.cs 尺寸校验完全匹配，切换表情零跳变。

用法示例：
  python tools/prep_emote.py source/emote_hungry.png Assets/emote_hungry/frame_00.png 194 179 200
  python tools/prep_emote.py --refine Assets/emote_hungry/frame_00.png Assets/emote_hungry/frame_00.png 194 179 200 --ground-clean
"""

from __future__ import annotations

import argparse
from collections import deque
from pathlib import Path

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage

try:
    from rembg import new_session, remove as rembg_remove  # type: ignore

    _HAS_REMBG = True
except Exception:
    _HAS_REMBG = False

_REMBG_SESSION = None


def _get_rembg_session():
    global _REMBG_SESSION
    if _REMBG_SESSION is None and _HAS_REMBG:
        _REMBG_SESSION = new_session("isnet-anime")
    return _REMBG_SESSION


def flood_background(rgb: np.ndarray) -> np.ndarray:
    """对白底/浅灰底图片做四角洪泛背景检测。"""
    h, w, _ = rgb.shape
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    candidate = ((mx - mn) < 16) & (mn > 115)
    loose = ((mx - mn) < 26) & (mn > 175)

    visited = np.zeros((h, w), dtype=bool)
    queue: deque[tuple[int, int]] = deque()

    for x in range(w):
        for y in (0, h - 1):
            if loose[y, x] and not visited[y, x]:
                visited[y, x] = True
                queue.append((y, x))

    for y in range(h):
        for x in (0, w - 1):
            if loose[y, x] and not visited[y, x]:
                visited[y, x] = True
                queue.append((y, x))

    while queue:
        y, x = queue.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and candidate[ny, nx] and not visited[ny, nx]:
                visited[ny, nx] = True
                queue.append((ny, nx))

    return visited


def keep_largest_component(alpha_u8: np.ndarray, thresh: int = 20) -> np.ndarray:
    """仅保留面积最大的前景主体连通域，彻底消除四周悬浮碎渣与噪点。"""
    mask = alpha_u8 > thresh
    labeled, count = ndimage.label(mask)
    if count == 0:
        return alpha_u8
    sizes = ndimage.sum(mask, labeled, range(1, count + 1))
    largest_id = int(np.argmax(sizes)) + 1
    keep = labeled == largest_id
    keep_dilated = ndimage.binary_dilation(keep, iterations=1)
    out = alpha_u8.copy()
    out[~keep_dilated] = 0
    return out


def clean_fringe_and_shadows(
    rgba_u8: np.ndarray,
    ground_clean: bool = True,
    crotch_clean: bool = False,
    foot_band_ratio: float = 0.88,
) -> np.ndarray:
    """核心精修管线：去白边光环 + 脚底投影清理 + 垂直细须剥离 + 边缘色彩去污 + 平滑抗锯齿。"""
    arr = rgba_u8.astype(np.float32).copy()
    rgb = arr[..., :3]
    alpha = arr[..., 3]
    h, w = alpha.shape

    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    sat = (mx - mn) / np.maximum(mx, 1.0)
    warmth = rgb[..., 0] - rgb[..., 2]  # R - B，暖黄色躯干较高，中性白/灰较低

    # 1. 先剔除明显孤立碎渣
    alpha = keep_largest_component(alpha.astype(np.uint8), thresh=20).astype(np.float32)

    # 2. 基于距离变换，对外缘 3.5px 内的中性白边与半透明白雾做定向清除
    fg = alpha > 25
    dist_from_bg = ndimage.distance_transform_edt(fg)

    halo_mask = (dist_from_bg <= 4.0) & (mn > 175) & (sat < 0.18) & (warmth < 28)
    mist_mask = (dist_from_bg <= 2.0) & (alpha < 195) & (mn > 150) & (sat < 0.24)
    alpha[halo_mask | mist_mask] = 0

    # 3. 封闭下肢/裆部区域的残留白底清除
    if crotch_clean:
        lower = np.zeros((h, w), dtype=bool)
        lower[int(h * 0.56):, :] = True
        crotch_white = lower & (mn > 180) & (sat < 0.19)
        alpha[crotch_white] = 0

    # 4. 脚底地面投影清理（同时消除脚掌旁紧贴地面的浅灰投影与细须）
    if ground_clean:
        foot_band = np.zeros((h, w), dtype=bool)
        foot_band[int(h * foot_band_ratio):, :] = True
        # 脚底浅灰/米灰投影：亮度偏高且缺乏脚掌深褐色/躯干强黄色的特征
        shadow_strip = foot_band & (mn > 125) & (sat < 0.26) & (warmth < 42)
        alpha[shadow_strip] = 0

        # 对最底部 10% 区域做轻度竖向开运算（3x1），切断 1~2px 极细水平阴影残丝而不伤及脚趾厚度
        bottom_start = int(h * 0.90)
        sub_fg = (alpha[bottom_start:, :] > 25).astype(np.uint8)
        v_kernel = np.ones((3, 1), dtype=np.uint8)
        sub_clean = cv2.morphologyEx(sub_fg, cv2.MORPH_OPEN, v_kernel)
        alpha[bottom_start:, :] = np.where(sub_clean > 0, alpha[bottom_start:, :], 0.0)

    # 5. 再次锁定最大连通域，清除被切断的残留投影碎片
    alpha = keep_largest_component(alpha.astype(np.uint8), thresh=20).astype(np.float32)

    # 6. 填补主体内部 1px 误伤孔洞，并对最外层 1.5px 做无白边柔和抗锯齿
    fg2 = ndimage.binary_fill_holes(alpha > 128)
    dist_in = ndimage.distance_transform_edt(fg2)
    blurred = cv2.GaussianBlur(fg2.astype(np.float32) * 255.0, (3, 3), 0.65)
    final_alpha = np.where(dist_in >= 2.0, 255.0, np.where(fg2, blurred, 0.0))

    # 7. 边缘色彩去污（Color Decontamination）：用主体内部可靠像素向外扩散覆盖边缘及透明区 RGB
    clean_rgb = rgb.copy()
    reliable = (dist_in >= 2.2) & (final_alpha > 240)
    known = reliable.copy()
    for _ in range(20):
        if known.all():
            break
        k_f = known.astype(np.float32)
        w_sum = cv2.boxFilter(k_f, -1, (3, 3), normalize=False, borderType=cv2.BORDER_REPLICATE)
        need = (~known) & (w_sum > 0)
        if not need.any():
            break
        for c in range(3):
            c_sum = cv2.boxFilter(
                clean_rgb[..., c] * k_f, -1, (3, 3), normalize=False, borderType=cv2.BORDER_REPLICATE
            )
            clean_rgb[..., c][need] = c_sum[need] / w_sum[need]
        known |= need

    body_px = clean_rgb[reliable]
    if len(body_px) > 0:
        clean_rgb[~known] = np.median(body_px, axis=0)

    return np.dstack([np.clip(clean_rgb, 0, 255), np.clip(final_alpha, 0, 255)]).astype(np.uint8)


def normalize_to_canvas(
    rgba_u8: np.ndarray,
    canvas_w: int = 179,
    canvas_h: int = 200,
    target_h: int = 194,
    bottom_margin: int = 2,
) -> Image.Image:
    """裁切透明余量、等比缩放至统一视觉高度并底部居中对齐。"""
    im = Image.fromarray(rgba_u8, "RGBA")
    bbox = im.getchannel("A").getbbox()
    if bbox is None:
        raise ValueError("抠图后没有有效前景像素，请检查输入图片。")

    cropped = im.crop(bbox)
    cw, ch = cropped.size
    scale = min((canvas_w - 6) / cw, target_h / ch)
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))

    # 透明区已完成色彩扩散，LANCZOS 缩放不会渗出白边
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))
    x = (canvas_w - nw) // 2
    y = canvas_h - nh - bottom_margin
    canvas.paste(resized, (x, y))
    return canvas


def extract_foreground(src_img: Image.Image, prefer_rembg: bool = True, refine_only: bool = False) -> np.ndarray:
    """提取前景 RGBA：若输入已带透明通道且开启 refine_only 则直接精修，否则执行语义/洪泛抠图。"""
    rgba = src_img.convert("RGBA")
    arr = np.asarray(rgba)
    has_transparency = (arr[..., 3] < 250).any()

    if refine_only and has_transparency:
        return arr

    if prefer_rembg and _HAS_REMBG and not has_transparency:
        cut = rembg_remove(
            rgba,
            session=_get_rembg_session(),
            alpha_matting=True,
            alpha_matting_foreground_threshold=240,
            alpha_matting_background_threshold=15,
            alpha_matting_erode_size=2,
        )
        return np.asarray(cut.convert("RGBA"))

    if has_transparency:
        return arr

    rgb = arr[..., :3].astype(np.int16)
    bg = flood_background(rgb)
    alpha = np.where(bg, 0, 255).astype(np.uint8)
    return np.dstack([arr[..., :3], alpha])


def process(
    src_path: str | Path,
    dst_path: str | Path,
    target_h: int = 194,
    canvas: tuple[int, int] = (179, 200),
    bottom_margin: int = 2,
    ground_clean: bool = True,
    crotch_clean: bool = False,
    refine_only: bool = False,
    prefer_rembg: bool = True,
) -> Image.Image:
    src_img = Image.open(src_path)
    raw_rgba = extract_foreground(src_img, prefer_rembg=prefer_rembg, refine_only=refine_only)
    cleaned = clean_fringe_and_shadows(
        raw_rgba,
        ground_clean=ground_clean,
        crotch_clean=crotch_clean,
    )
    out = normalize_to_canvas(
        cleaned,
        canvas_w=canvas[0],
        canvas_h=canvas[1],
        target_h=target_h,
        bottom_margin=bottom_margin,
    )
    Path(dst_path).parent.mkdir(parents=True, exist_ok=True)
    out.save(dst_path, dpi=(96, 96))

    arr = np.asarray(out)
    opaque_ratio = 100.0 * (arr[..., 3] > 128).mean()
    _, comp_count = ndimage.label(arr[..., 3] > 20)
    print(
        f"[OK] {src_path} -> {dst_path} | size={out.size} | "
        f"opaque={opaque_ratio:.1f}% | components={comp_count}"
    )
    return out


def main() -> None:
    parser = argparse.ArgumentParser(description="DeskPet 贴图高精度抠图与画布归一化工具")
    parser.add_argument("src", help="输入图片路径")
    parser.add_argument("dst", help="输出 PNG 路径")
    parser.add_argument("target_h", type=int, nargs="?", default=194, help="角色目标视觉高度（默认 194）")
    parser.add_argument("canvas_w", type=int, nargs="?", default=179, help="输出画布宽度（默认 179）")
    parser.add_argument("canvas_h", type=int, nargs="?", default=200, help="输出画布高度（默认 200）")
    parser.add_argument("--refine", action="store_true", help="对已有透明通道图片直接执行边缘精修")
    parser.add_argument("--no-ground-clean", action="store_true", help="关闭脚底地面投影清理")
    parser.add_argument("--crotch-clean", action="store_true", help="开启下肢封闭区残留白底清理")
    parser.add_argument("--no-rembg", action="store_true", help="强制使用本地 OpenCV/SciPy 管线")
    args = parser.parse_args()

    process(
        src_path=args.src,
        dst_path=args.dst,
        target_h=args.target_h,
        canvas=(args.canvas_w, args.canvas_h),
        ground_clean=not args.no_ground_clean,
        crotch_clean=args.crotch_clean,
        refine_only=args.refine,
        prefer_rembg=not args.no_rembg,
    )


if __name__ == "__main__":
    main()
