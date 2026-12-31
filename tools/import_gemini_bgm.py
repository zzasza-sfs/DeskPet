#!/usr/bin/env python3
"""
自动扫描下载目录（默认 D:\\下载 及用户 Downloads），将从 Gemini 网页版下载的
DeskPet 小窝背景音乐自动匹配重命名并导入至 Assets/bgm/（以及已存在的输出目录）。

用法：
    python tools/import_gemini_bgm.py
    python tools/import_gemini_bgm.py --src "D:\\下载"
"""
from __future__ import annotations

import argparse
import os
import re
import shutil
from pathlib import Path

PROJECT_ROOT = Path(__file__).resolve().parent.parent
BGM_DIR = PROJECT_ROOT / "Assets" / "bgm"

# Track ID -> (显示名称, 已知 Gemini 生成曲名/文件前缀列表, 允许的扩展名优先级)
TRACK_MAPPING: dict[str, tuple[str, list[str]]] = {
    "bgm_room_cozy_day": (
        "小窝 · 晴日暖居",
        ["sunlight_on_the_rug", "sunlight on the rug"],
    ),
    "bgm_room_nostalgic_night": (
        "小窝 · 深夜雨窗",
        ["tracing_the_pane", "tracing the pane"],
    ),
    "bgm_room_neighbor_party": (
        "小窝 · 邻里串门",
        ["pudding_on_the_porch", "pudding on the porch"],
    ),
    "bgm_farm_sunny_work": (
        "菜园 · 晨风耕作",
        ["morning_in_the_garden", "morning in the garden"],
    ),
    "bgm_farm_harvest_joy": (
        "菜园 · 丰收欢庆",
        ["golden_harvest_jubilee", "golden harvest jubilee"],
    ),
    "bgm_fishing_idle": (
        "湖畔 · 静水候鱼",
        ["last_ripple_at_the_pier", "last ripple at the pier"],
    ),
    "bgm_fishing_fight_urgent": (
        "湖畔 · 巨物咬钩",
        ["tug_of_the_river_giant", "tug of the river giant"],
    ),
    "bgm_store_browse": (
        "杂货铺 · 市集漫步",
        ["market_day_waltz", "market day waltz"],
    ),
    "bgm_store_hot_deal": (
        "杂货铺 · 高价热卖",
        ["victory_lap_at_the_bazaar", "victory lap at the bazaar"],
    ),
    "bgm_time_morning": (
        "时段纯乐 · 晨光初晓",
        ["where_the_dew_meets_dawn", "where the dew meets dawn"],
    ),
    "bgm_time_noon": (
        "时段纯乐 · 暖阳午后",
        ["afternoon_in_the_orchard", "afternoon in the orchard"],
    ),
    "bgm_time_dusk": (
        "时段纯乐 · 琥珀黄昏",
        ["amber_waters_at_dusk", "amber waters at dusk"],
    ),
    "bgm_time_night": (
        "时段纯乐 · 星夜微澜",
        ["lanterns_at_midnight", "lanterns at midnight"],
    ),
}

ALLOWED_EXTS = {".mp3": 0, ".m4a": 1, ".wav": 2, ".mp4": 3}


def normalize(name: str) -> str:
    s = name.lower()
    s = re.sub(r"\s*\(\d+\)\s*$", "", s)
    s = re.sub(r"[^a-z0-9\u4e00-\u9fff]+", "_", s).strip("_")
    return s


def discover_search_dirs(extra: list[str]) -> list[Path]:
    dirs: list[Path] = []
    for raw in extra:
        p = Path(raw)
        if p.is_dir():
            dirs.append(p)
    for candidate in [Path(r"D:\下载"), Path.home() / "Downloads", Path.home() / "Desktop"]:
        if candidate.is_dir() and candidate not in dirs:
            dirs.append(candidate)
    return dirs


def find_match(search_dirs: list[Path], track_id: str, aliases: list[str]) -> Path | None:
    targets = {normalize(track_id)} | {normalize(a) for a in aliases if a}
    candidates: list[tuple[int, float, Path]] = []
    for d in search_dirs:
        for entry in d.iterdir():
            if not entry.is_file():
                continue
            ext = entry.suffix.lower()
            if ext not in ALLOWED_EXTS:
                continue
            if entry.stat().st_size < 4096:
                continue
            stem_norm = normalize(entry.stem)
            if stem_norm in targets or any(t and t in stem_norm for t in targets):
                candidates.append((ALLOWED_EXTS[ext], -entry.stat().st_mtime, entry))
    if not candidates:
        return None
    candidates.sort(key=lambda x: (x[0], x[1]))
    return candidates[0][2]


def sync_to_bin_outputs(dest_file: Path) -> None:
    for cfg in ("Debug", "Release"):
        bin_bgm = PROJECT_ROOT / "bin" / cfg / "net10.0-windows" / "Assets" / "bgm"
        if bin_bgm.parent.is_dir():
            bin_bgm.mkdir(parents=True, exist_ok=True)
            try:
                shutil.copy2(dest_file, bin_bgm / dest_file.name)
            except OSError:
                pass


def main() -> int:
    parser = argparse.ArgumentParser(description="Import Gemini generated BGM tracks into DeskPet Assets/bgm/")
    parser.add_argument("--src", action="append", default=[], help="Additional folder(s) to scan")
    args = parser.parse_args()

    BGM_DIR.mkdir(parents=True, exist_ok=True)
    search_dirs = discover_search_dirs(args.src)
    print("扫描目录:", ", ".join(str(d) for d in search_dirs))

    imported = 0
    existing = 0
    missing: list[tuple[str, str, list[str]]] = []

    for track_id, (label, aliases) in TRACK_MAPPING.items():
        # Check if already present in Assets/bgm
        already = [BGM_DIR / f"{track_id}{ext}" for ext in ALLOWED_EXTS if (BGM_DIR / f"{track_id}{ext}").exists()]
        src = find_match(search_dirs, track_id, aliases)
        if src is not None:
            dest = BGM_DIR / f"{track_id}{src.suffix.lower()}"
            shutil.copy2(src, dest)
            sync_to_bin_outputs(dest)
            imported += 1
            print(f"[导入成功] {track_id:26s} ({label}) <- {src.name}")
        elif already:
            existing += 1
            sync_to_bin_outputs(already[0])
            print(f"[已存在]   {track_id:26s} ({label}) = {already[0].name}")
        else:
            missing.append((track_id, label, aliases))

    print(f"\n汇总：本次新导入 {imported} 首，已有 {existing} 首，待下载 {len(missing)} 首。")
    if missing:
        print("尚未在下载目录找到的曲目：")
        for track_id, label, aliases in missing:
            hint = f" (Gemini 文件名提示: {', '.join(aliases)})" if aliases else ""
            print(f"  - {track_id:26s} {label}{hint}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
