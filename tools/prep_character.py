"""DeskPet 待机角色图与托盘图标一键生成脚本（P0 升级版）。

功能：
1. 从 `source/character_src.png` 执行去白边、去孤立噪点、边缘色彩去污与 179x200 画布归一化，生成 `Assets/character.png`；
2. 同步基于高质量透明待机图重新生成多尺寸托盘图标 `Assets/app.ico`（16/24/32/48/64/256）；
3. 可通过 `--all` 一次性批量精修待机图与全部情绪贴图，并同步到 `bin/Release/net10.0-windows/Assets/`（若目录存在）。
"""

from __future__ import annotations

import argparse
import shutil
from pathlib import Path

from PIL import Image

from prep_emote import process

ROOT = Path(__file__).resolve().parent.parent


def build_tray_icon(character_png: Path, ico_path: Path) -> None:
    """将透明角色图居中放入正方形画布，导出多分辨率 Windows 托盘 ICO。"""
    img = Image.open(character_png).convert("RGBA")
    bbox = img.getchannel("A").getbbox()
    if bbox:
        img = img.crop(bbox)

    side = max(img.width, img.height)
    pad = int(round(side * 0.06))
    canvas_side = side + pad * 2
    square = Image.new("RGBA", (canvas_side, canvas_side), (0, 0, 0, 0))
    square.paste(img, ((canvas_side - img.width) // 2, (canvas_side - img.height) // 2))

    # 放大到 256 作为最高清基准，再生成多尺寸 ICO
    base_256 = square.resize((256, 256), Image.Resampling.LANCZOS)
    sizes = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (256, 256)]
    ico_path.parent.mkdir(parents=True, exist_ok=True)
    base_256.save(ico_path, format="ICO", sizes=sizes)
    print(f"[OK] Generated multi-size tray icon -> {ico_path}")


def sync_to_bin(assets_dir: Path) -> None:
    bin_assets = ROOT / "bin" / "Release" / "net10.0-windows" / "Assets"
    if not bin_assets.exists():
        return
    for src in assets_dir.rglob("*"):
        if src.is_file():
            rel = src.relative_to(assets_dir)
            dst = bin_assets / rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(src, dst)
    print(f"[OK] Synced updated Assets -> {bin_assets}")


def main() -> None:
    parser = argparse.ArgumentParser(description="DeskPet 角色贴图与托盘图标生成工具")
    parser.add_argument("--all", action="store_true", help="同时精修全部 emote_* 表情贴图")
    parser.add_argument("--sync-bin", action="store_true", help="同步复制到 Release 输出目录 Assets")
    args = parser.parse_args()

    src_idle = ROOT / "source" / "character_src.png"
    dst_idle = ROOT / "Assets" / "character.png"
    ico_path = ROOT / "Assets" / "app.ico"

    if not src_idle.exists():
        src_idle = dst_idle

    process(
        src_path=src_idle,
        dst_path=dst_idle,
        target_h=196,
        canvas=(179, 200),
        bottom_margin=2,
        ground_clean=False,
        crotch_clean=False,
        refine_only=True,
    )
    build_tray_icon(dst_idle, ico_path)

    if args.all:
        tasks = [
            ("Assets/emote_hungry/frame_00.png", True, True),
            ("Assets/emote_laugh/frame_00.png", True, False),
            ("Assets/emote_sad/frame_00.png", True, False),
        ]
        for rel, g_clean, c_clean in tasks:
            p = ROOT / rel
            if p.exists():
                process(
                    src_path=p,
                    dst_path=p,
                    target_h=194,
                    canvas=(179, 200),
                    bottom_margin=2,
                    ground_clean=g_clean,
                    crotch_clean=c_clean,
                    refine_only=True,
                )

    if args.sync_bin:
        sync_to_bin(ROOT / "Assets")


if __name__ == "__main__":
    main()
