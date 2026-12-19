#!/usr/bin/env python3
"""Generate the shared four-dot Swift Share application icon for Windows."""
from __future__ import annotations

import sys
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]


def create_icon() -> Image.Image:
    image = Image.new("RGBA", (256, 256), (8, 21, 34, 0))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle(
        (5, 5, 251, 251),
        radius=62,
        fill=(8, 21, 34, 255),
        outline=(49, 81, 109, 255),
        width=3,
    )

    centers = ((94, 94), (162, 94), (94, 162), (162, 162))
    colors = (
        (136, 216, 255, 255),
        (116, 229, 194, 255),
        (116, 229, 194, 255),
        (136, 216, 255, 255),
    )
    radius = 18
    for (center_x, center_y), color in zip(centers, colors):
        draw.ellipse(
            (
                center_x - radius,
                center_y - radius,
                center_x + radius,
                center_y + radius,
            ),
            fill=color,
        )
    return image


def main() -> None:
    if len(sys.argv) != 2 or sys.argv[1] != "windows":
        raise SystemExit("Usage: python assets/generate_app_icon.py windows")

    output = ROOT / "windows" / "Assets" / "SwiftShare.ico"
    output.parent.mkdir(parents=True, exist_ok=True)
    create_icon().save(
        output,
        format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )
    print(f"Generated shared four-dot Windows app icon: {output}")


if __name__ == "__main__":
    main()
