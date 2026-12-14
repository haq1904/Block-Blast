#!/usr/bin/env python3
"""
Deterministic generator for CozyStationeryUI GameCenter Soft-Stationery sprites.

Renders the 9 modular RGBA PNG components defined in
Assets/Art/UI/CozyStationeryUI/GameCenter/manifest.json using 2x supersampling
so rounded borders, bevels, and highlights remain smooth when 9-sliced in Unity.

Usage (from project root using the temporary Tools/UIAssets venv):
    python Tools/UIAssets/generate_game_center_soft_sprites.py
    python Tools/UIAssets/generate_game_center_soft_sprites.py --output-dir Assets/Art/UI/CozyStationeryUI/GameCenter/Components
"""

from __future__ import annotations

import argparse
from pathlib import Path
from typing import Tuple

from PIL import Image, ImageDraw

ColorRGBA = Tuple[int, int, int, int]


def hex_rgba(hex_color: str, alpha: int = 255) -> ColorRGBA:
    raw = hex_color.lstrip("#")
    return (
        int(raw[0:2], 16),
        int(raw[2:4], 16),
        int(raw[4:6], 16),
        alpha,
    )


def lerp_color(c1: ColorRGBA, c2: ColorRGBA, t: float) -> ColorRGBA:
    t = max(0.0, min(1.0, t))
    return (
        int(round(c1[0] + (c2[0] - c1[0]) * t)),
        int(round(c1[1] + (c2[1] - c1[1]) * t)),
        int(round(c1[2] + (c2[2] - c1[2]) * t)),
        int(round(c1[3] + (c2[3] - c1[3]) * t)),
    )


def make_vertical_gradient(width: int, height: int, top: ColorRGBA, bottom: ColorRGBA) -> Image.Image:
    grad = Image.new("RGBA", (width, height))
    pixels = grad.load()
    denom = max(1, height - 1)
    for y in range(height):
        col = lerp_color(top, bottom, y / denom)
        for x in range(width):
            pixels[x, y] = col
    return grad


def canonicalize_alpha(img: Image.Image) -> Image.Image:
    r, g, b, a = img.split()
    a_clean = a.point(lambda p: p if p >= 4 else 0)
    mask = a_clean.point(lambda p: 255 if p > 0 else 0)
    zero = Image.new("L", img.size, 0)
    return Image.merge(
        "RGBA",
        (
            Image.composite(r, zero, mask),
            Image.composite(g, zero, mask),
            Image.composite(b, zero, mask),
            a_clean,
        ),
    )


def draw_soft_card(
    width: int,
    height: int,
    pad: int,
    radius: int,
    top_hex: str,
    bot_hex: str,
    border_hex: str,
    bevel_hex: str,
    border_w: int = 4,
    recessed: bool = False,
    glossy: bool = True,
    shadow_offset: int = 5,
    sheen_vertical: bool = False,
) -> Image.Image:
    """Render an anti-aliased RGBA UI sprite using 2x supersampling.

    All opaque pixels stay strictly inside [pad, pad, width - pad, height - pad]
    so optical center equals (0.5, 0.5) and padding constraints pass cleanly.
    """
    ss = 2
    sw, sh = width * ss, height * ss
    sp = pad * ss
    sr = radius * ss
    sbw = border_w * ss
    sso = 0 if recessed else shadow_offset * ss

    canvas = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))

    # Keep total bounding box (body + bottom thickness shadow) centered in [sp..sw-sp, sp..sh-sp]
    x0 = sp
    x1 = sw - sp - 1
    y0 = sp
    y1 = sh - sp - 1 - sso

    # 1. Soft bottom paper thickness / drop lip inside outer padding
    if sso > 0:
        shadow_layer = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
        sd = ImageDraw.Draw(shadow_layer)
        sd.rounded_rectangle(
            [x0, y0 + sso, x1, y1 + sso],
            radius=sr,
            fill=hex_rgba(bevel_hex, 155),
        )
        canvas = Image.alpha_composite(canvas, shadow_layer)

    # 2. Main gradient fill clipped to rounded rectangle
    mask = Image.new("L", (sw, sh), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle([x0, y0, x1, y1], radius=sr, fill=255)

    body_w = x1 - x0 + 1
    body_h = y1 - y0 + 1
    grad_patch = make_vertical_gradient(body_w, body_h, hex_rgba(top_hex), hex_rgba(bot_hex))
    grad_full = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    grad_full.paste(grad_patch, (x0, y0))

    body_layer = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    body_layer.paste(grad_full, (0, 0), mask)
    canvas = Image.alpha_composite(canvas, body_layer)

    # 3. Inner bevel / recessed top shadow / cozy glossy highlight
    fx_layer = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    fd = ImageDraw.Draw(fx_layer)
    if recessed:
        fd.rectangle(
            [x0, y0, x1, y0 + 6 * ss],
            fill=hex_rgba(bevel_hex, 125),
        )
    else:
        fd.rectangle(
            [x0, y1 - 8 * ss, x1, y1],
            fill=hex_rgba(bevel_hex, 72),
        )
        if glossy:
            if sheen_vertical:
                sheen_x0 = x0 + 8 * ss
                sheen_w = max(5 * ss, int(body_w * 0.16))
                sheen_y0 = y0 + 14 * ss
                sheen_y1 = y1 - 14 * ss
                if sheen_y1 > sheen_y0 + 8:
                    fd.rounded_rectangle(
                        [sheen_x0, sheen_y0, sheen_x0 + sheen_w, sheen_y1],
                        radius=sheen_w // 2,
                        fill=(255, 255, 255, 130),
                    )
            else:
                sheen_w = min(64 * ss, int(body_w * 0.22))
                sheen_h = max(7 * ss, min(11 * ss, int(body_h * 0.14)))
                sx0 = x0 + 18 * ss
                sy0 = y0 + 9 * ss
                fd.rounded_rectangle(
                    [sx0, sy0, sx0 + sheen_w, sy0 + sheen_h],
                    radius=sheen_h // 2,
                    fill=(255, 255, 255, 150),
                )

    clipped_fx = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    clipped_fx.paste(fx_layer, (0, 0), mask)
    canvas = Image.alpha_composite(canvas, clipped_fx)

    # 4. Crisp rounded outer border
    border_layer = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    bd = ImageDraw.Draw(border_layer)
    bd.rounded_rectangle(
        [x0, y0, x1, y1],
        radius=sr,
        outline=hex_rgba(border_hex, 255),
        width=sbw,
    )
    canvas = Image.alpha_composite(canvas, border_layer)

    # Downsample cleanly to target dimensions and zero out hidden RGB on alpha == 0
    down = canvas.resize((width, height), Image.Resampling.LANCZOS)
    return canonicalize_alpha(down)


def draw_capsule_progress_fill(
    width: int,
    height: int,
    pad: int,
    top_hex: str,
    bot_hex: str,
    border_hex: str,
    bevel_hex: str,
) -> Image.Image:
    """Render a full-capsule horizontal progress fill matching CozyStationeryUI controls."""
    inner_h = height - pad * 2
    radius = inner_h // 2
    return draw_soft_card(
        width=width,
        height=height,
        pad=pad,
        radius=radius,
        top_hex=top_hex,
        bot_hex=bot_hex,
        border_hex=border_hex,
        bevel_hex=bevel_hex,
        border_w=4,
        recessed=False,
        glossy=True,
        shadow_offset=0,
        sheen_vertical=False,
    )


def generate_all(output_dir: Path) -> None:
    output_dir.mkdir(parents=True, exist_ok=True)

    specs = {
        "gc_card_hero_soft.png": draw_soft_card(
            480, 224, pad=18, radius=28,
            top_hex="#FFFDF6", bot_hex="#FDEFD2",
            border_hex="#E0A872", bevel_hex="#D4955F",
            border_w=4, recessed=False, glossy=True, shadow_offset=5,
        ),
        "gc_card_tile_soft.png": draw_soft_card(
            480, 224, pad=18, radius=26,
            top_hex="#FFFDF8", bot_hex="#FFF7E8",
            border_hex="#E6BC92", bevel_hex="#DFB081",
            border_w=4, recessed=False, glossy=True, shadow_offset=4,
        ),
        "gc_card_tile_warm.png": draw_soft_card(
            480, 224, pad=18, radius=26,
            top_hex="#FDF0D5", bot_hex="#F8E3BC",
            border_hex="#DFAF7E", bevel_hex="#D49E6A",
            border_w=4, recessed=False, glossy=True, shadow_offset=4,
        ),
        "gc_card_tile_unlocked.png": draw_soft_card(
            480, 224, pad=18, radius=26,
            top_hex="#F9FFF7", bot_hex="#ECFCE8",
            border_hex="#88C98D", bevel_hex="#79BD7E",
            border_w=4, recessed=False, glossy=True, shadow_offset=4,
        ),
        "gc_tab_tray_soft.png": draw_soft_card(
            480, 112, pad=18, radius=22,
            top_hex="#F1DCBC", bot_hex="#F7E7CD",
            border_hex="#D7A272", bevel_hex="#CFA070",
            border_w=4, recessed=True, glossy=False, shadow_offset=0,
        ),
        "gc_tab_active_gold.png": draw_soft_card(
            480, 112, pad=18, radius=20,
            top_hex="#FFE96B", bot_hex="#F5B422",
            border_hex="#5A1728", bevel_hex="#D98C12",
            border_w=4, recessed=False, glossy=True, shadow_offset=4,
        ),
        "gc_progress_fill_gold.png": draw_capsule_progress_fill(
            480, 112, pad=18,
            top_hex="#FFE45E", bot_hex="#F5AF1D",
            border_hex="#5A1728", bevel_hex="#D98C12",
        ),
        "gc_bar_track_soft.png": draw_soft_card(
            96, 224, pad=18, radius=18,
            top_hex="#F4E0BE", bot_hex="#F7E8CE",
            border_hex="#D9B082", bevel_hex="#D2A373",
            border_w=3, recessed=True, glossy=False, shadow_offset=0,
        ),
        "gc_bar_fill_soft.png": draw_soft_card(
            96, 224, pad=18, radius=16,
            top_hex="#FFFFFF", bot_hex="#F0ECE6",
            border_hex="#FFFFFF", bevel_hex="#E2DAD0",
            border_w=2, recessed=False, glossy=True, shadow_offset=0,
            sheen_vertical=True,
        ),
    }

    for filename, image in specs.items():
        target = output_dir / filename
        image.save(target, format="PNG")
        print(f"Generated {target.as_posix()} ({image.width}x{image.height}, {image.mode})")


def main() -> int:
    project_root = Path(__file__).resolve().parent.parent.parent
    default_out = project_root / "Assets" / "Art" / "UI" / "CozyStationeryUI" / "GameCenter" / "Components"

    parser = argparse.ArgumentParser(description="Generate CozyStationeryUI GameCenter Soft-Stationery PNGs.")
    parser.add_argument(
        "--output-dir",
        type=Path,
        default=default_out,
        help="Destination directory for individual component PNGs.",
    )
    args = parser.parse_args()
    generate_all(args.output_dir)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
