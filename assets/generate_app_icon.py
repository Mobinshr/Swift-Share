#!/usr/bin/env python3
"""Decode the shared Swift Share launcher artwork into platform icon files.

The canonical artwork is stored as base64 text so it can be reviewed and committed
through the repository's text-only file workflow.
"""
from __future__ import annotations

import base64
import io
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "assets" / "swift-share-wifi-icon.png.b64"


def load_icon() -> Image.Image:
    encoded = SOURCE.read_text(encoding="ascii").strip()
    raw = base64.b64decode(encoded, validate=True)
    image = Image.open(io.BytesIO(raw)).convert("RGBA")
    if image.size != (256, 256):
        raise SystemExit(f"Expected a 256x256 icon, got {image.size}")
    return image


def main() -> None:
    if len(sys.argv) != 2 or sys.argv[1] not in {"windows"}:
        raise SystemExit("Usage: python assets/generate_app_icon.py windows")

    icon = load_icon()
    if sys.argv[1] == "windows":
        output = ROOT / "windows" / "Assets" / "SwiftShare.ico"
        output.parent.mkdir(parents=True, exist_ok=True)
        icon.save(
            output,
            format="ICO",
            sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
        )
        print(f"Generated Windows app icon: {output}")


if __name__ == "__main__":
    main()
