#!/usr/bin/env python3
"""Fail CI if retired Bluetooth or browser Web Share transport code reappears."""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
FORBIDDEN_TRANSPORT = re.compile(r"bluetooth|rfcomm|BLUETOOTH_", re.IGNORECASE)
FORBIDDEN_WEB_SHARE = re.compile(
    r"LocalWebShareServer|BrowserShareCard|browserShare|WebShare",
    re.IGNORECASE,
)
FORBIDDEN_WPF = re.compile(
    r"<UseWPF\\s*>|PresentationFramework|System\\.Windows(?:\\.|;)|System\\.Xaml",
    re.IGNORECASE,
)
TEXT_SUFFIXES = {
    ".kt", ".java", ".xml", ".cs", ".xaml", ".csproj", ".md",
    ".kts", ".props", ".targets",
}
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
    candidates = (
        path for path in scan_root.rglob("*")
        if path.is_file() and path.suffix.lower() in TEXT_SUFFIXES
    )
    for path in candidates:
        try:
            content = path.read_text(encoding="utf-8")
        except UnicodeDecodeError as error:
            raise SystemExit(
                f"Expected UTF-8 source file: {path.relative_to(ROOT)} ({error})"
            ) from error

        for line_number, line in enumerate(content.splitlines(), start=1):
            if FORBIDDEN_TRANSPORT.search(line):
                violations.append(
                    f"{path.relative_to(ROOT)}:{line_number}: {line.strip()}"
                )
            if FORBIDDEN_WEB_SHARE.search(line):
                violations.append(
                    f"{path.relative_to(ROOT)}:{line_number}: {line.strip()}"
                )
            if FORBIDDEN_WPF.search(line):
                violations.append(
                    f"{path.relative_to(ROOT)}:{line_number}: WPF dependency: {line.strip()}"
                )

for path in SCAN_FILES:
    if not path.is_file():
        raise SystemExit(f"Required documentation file is missing: {path.relative_to(ROOT)}")
    for line_number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), start=1):
        if FORBIDDEN_TRANSPORT.search(line):
            violations.append(
                f"{path.relative_to(ROOT)}:{line_number}: {line.strip()}"
            )

if violations:
    print("Retired transport references were found:")
    print("\n".join(violations))
    sys.exit(1)

manifest_path = ROOT / "android" / "app" / "src" / "main" / "AndroidManifest.xml"
manifest = manifest_path.read_text(encoding="utf-8")
if re.search(r"android\.permission\.BLUETOOTH", manifest, re.IGNORECASE):
    raise SystemExit("AndroidManifest.xml still declares a Bluetooth permission.")

legacy_windows_project = ROOT / "windows" / "SwiftShare.csproj"
if legacy_windows_project.exists():
    raise SystemExit("The retired WPF Windows application project still exists.")

core_project = ROOT / "windows" / "SwiftShare.Core.csproj"
winui_project = ROOT / "windows" / "WinUI" / "SwiftShare.WinUI.csproj"
for project in (core_project, winui_project):
    if not project.is_file():
        raise SystemExit(
            f"Required Windows project is missing: {project.relative_to(ROOT)}"
        )
    project_content = project.read_text(encoding="utf-8")
    if "InTheHand.Net.Bluetooth" in project_content:
        raise SystemExit(
            f"{project.relative_to(ROOT)} still references the retired Bluetooth package."
        )
    if "<UseWPF>true</UseWPF>" in project_content:
        raise SystemExit(
            f"{project.relative_to(ROOT)} still enables the retired WPF desktop UI."
        )

if "<UseWinUI>true</UseWinUI>" not in winui_project.read_text(encoding="utf-8"):
    raise SystemExit("The Windows desktop project is not configured for WinUI 3.")

if (ROOT / "android" / "app" / "src" / "main" / "java" /
        "com" / "swiftshare" / "android" / "LocalWebShareServer.kt").exists():
    raise SystemExit("The retired Android browser Web Share server still exists.")

print(
    "Verified: Android and Windows use direct Wi-Fi only; Bluetooth, browser Web Share, and WPF dependencies are absent; Windows is WinUI 3 with a shared Core project."
)
