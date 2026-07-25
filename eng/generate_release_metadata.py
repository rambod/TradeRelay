#!/usr/bin/env python3
import hashlib
import json
import pathlib
import sys
import xml.etree.ElementTree as ET

release_dir = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "artifacts/release").resolve()
root = pathlib.Path(__file__).resolve().parents[1]
version = sys.argv[2] if len(sys.argv) > 2 else ET.parse(root / "Directory.Build.props").getroot().findtext(".//Version")
if not version:
    raise SystemExit("Directory.Build.props does not define Version.")
archives = sorted(list(release_dir.glob("TradeRelay-*.zip")) + list(release_dir.glob("TradeRelay-*.tar.gz")))
items = []
for archive in archives:
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    state_file = pathlib.Path(str(archive) + ".signing-state")
    signing = state_file.read_text(encoding="utf-8").strip() if state_file.exists() else "unsigned"
    items.append({"file": archive.name, "sha256": digest, "bytes": archive.stat().st_size, "signing": signing})

metadata = {
    "schemaVersion": "1.0",
    "product": "TradeRelay",
    "version": version,
    "architectures": ["arm64", "x64"],
    "artifacts": items,
}
(release_dir / "release-metadata.json").write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8")
with (release_dir / "SHA256SUMS").open("w", encoding="utf-8", newline="\n") as checksums:
    for item in items:
        checksums.write(f'{item["sha256"]}  {item["file"]}\n')

notes = [
    f"# TradeRelay {version}",
    "",
    "TradeRelay is a local, safety-first operator console for multi-exchange inspection and explicitly enabled Bybit trading workflows.",
    "",
    "This release repairs Live readiness and approval feedback, makes the operator console responsive, and clarifies configurable risk ceilings without weakening any trading gate.",
    "",
    "## Package signing",
    "",
]
for item in items:
    notes.append(f'- `{item["file"]}` — **{item["signing"]}**')
notes.extend([
    "",
    "Unsigned packages are expected when maintainer signing credentials are not configured. Verify every download with `SHA256SUMS` and review `release-metadata.json` before opening it.",
    "",
    "## Safety reminder",
    "",
    "Every launch starts with trading disabled. Live trading always requires an explicit desktop enablement flow. TradeRelay rejects withdrawal-enabled keys and never blindly retries ambiguous order submissions.",
])
(release_dir / "RELEASE_NOTES.md").write_text("\n".join(notes) + "\n", encoding="utf-8")
