#!/usr/bin/env python3
"""Fail CI if the retired Bluetooth transport reappears in Swift Share sources."""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
FORBIDDEN = re.compile(r"bluetooth|rfcomm|BLUETOOTH_", re.IGNORECASE)
TEXT_SUFFIXES = {".kt", ".java", ".xml", ".cs", ".xaml", ".csproj", ".md", ".kts", ".props", ".targets"}
SCAN_ROOTS = (
    ROOT / "android" / "app" / "src" / "main",
    ROOT / "windows",
    ROOT / "tests",
    ROOT / "protocol",
)
SCAN_FILES = (ROOT / "README.md",)

violations: list[str] = []

for scan_root in SCAN_ROOTS:
    if not scan_root.exists():
        raise SystemExit(f"Required source directory is missing: {scan_root.relative_to(ROOT)}")
    candidates = (path for path in scan_root.rglob("*") if path.is_file() and path.suffix.lower() in TEXT_SUFFIXES)
    for path in candidates:
        try:
            content = path.read_text(encoding="utf-8")
        except UnicodeDecodeError as error:
            raise SystemExit(f"Expected UTF-8 source file: {path.relative_to(ROOT)} ({error})") from error
        for line_number, line in enumerate(content.splitlines(), start=1):
            if FORBIDDEN.search(line):
                violations.append(f"{path.relative_to(ROOT)}:{line_number}: {line.strip()}")

for path in SCAN_FILES:
    if not path.is_file():
        raise SystemExit(f"Required documentation file is missing: {path.relative_to(ROOT)}")
    for line_number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), start=1):
        if FORBIDDEN.search(line):
            violations.append(f"{path.relative_to(ROOT)}:{line_number}: {line.strip()}")

if violations:
    print("Retired Bluetooth transport references were found:")
    print("\n".join(violations))
    sys.exit(1)

manifest = (ROOT / "android" / "app" / "src" / "main" / "AndroidManifest.xml").read_text(encoding="utf-8")
if re.search(r"android\.permission\.BLUETOOTH", manifest, re.IGNORECASE):
    raise SystemExit("AndroidManifest.xml still declares a Bluetooth permission.")

project = (ROOT / "windows" / "SwiftShare.csproj").read_text(encoding="utf-8")
if "InTheHand.Net.Bluetooth" in project:
    raise SystemExit("Windows project still references the retired Bluetooth package.")

print("Verified: Swift Share source, UI, permissions, dependencies, tests, and protocol docs are Wi-Fi-only.")
