from pathlib import Path
import re
import sys

workflow = Path(".github/workflows/build.yml").read_text(encoding="utf-8")
required = (
    "releases?per_page=20",
    "baselineRelease",
    "browser_download_url",
    "legacyAsset.digest",
    "candidateVersion -lt $currentVersion",
    'Authorization = "Bearer $env:GH_TOKEN"',
)
missing = [item for item in required if item not in workflow]
if missing:
    raise SystemExit("Windows upgrade baseline is missing required dynamic-release checks: " + ", ".join(missing))

if re.search(r"\$legacyVersion\s*=\s*['\"]\d+\.\d+\.\d+['\"]", workflow):
    raise SystemExit("Windows upgrade baseline must not pin a fixed release version.")

if "66e7f8e4e7a9826c93095e58e02f96de9a848119c77afe752d55ed50f3c41f83" in workflow:
    raise SystemExit("Windows upgrade baseline still contains the retired v4.0.3 digest.")

print("Verified that Windows upgrade tests select and authenticate the latest prior stable release dynamically.")
