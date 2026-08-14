#!/usr/bin/env bash
set -euo pipefail

rid="${1:?usage: package-windows.sh <win-arm64|win-x64> [output-directory]}"
output_root="${2:-artifacts/release}"
repo_root="$(cd "$(dirname "$0")/.." && pwd)"
configured_version="$(sed -n 's:.*<Version>\([^<]*\)</Version>.*:\1:p' "$repo_root/Directory.Build.props")"
version="${TRADERELAY_VERSION:-$configured_version}"
test -n "$version"

case "$rid" in
  win-arm64|win-x64) ;;
  *) printf 'Unsupported Windows RID: %s\n' "$rid" >&2; exit 2 ;;
esac

publish_dir="$repo_root/artifacts/publish/$rid"
archive="$repo_root/$output_root/TradeRelay-$version-$rid.zip"
python3 - "$publish_dir" "$(dirname "$archive")" <<'PY'
from pathlib import Path
import shutil
import sys

publish = Path(sys.argv[1])
if publish.exists():
    shutil.rmtree(publish)
publish.mkdir(parents=True)
Path(sys.argv[2]).mkdir(parents=True, exist_ok=True)
PY

dotnet publish "$repo_root/src/TradeRelay.Desktop/TradeRelay.Desktop.csproj" \
  --configuration Release \
  --runtime "$rid" \
  --self-contained true \
  --no-restore \
  --output "$publish_dir" \
  -p:DebugType=None \
  -p:DebugSymbols=false

python3 - "$publish_dir" "$archive" <<'PY'
from pathlib import Path
import sys
import zipfile

source = Path(sys.argv[1])
archive = Path(sys.argv[2])
if archive.exists():
    archive.unlink()
with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as output:
    for item in sorted(path for path in source.rglob("*") if path.is_file()):
        info = zipfile.ZipInfo(item.relative_to(source).as_posix(), (1980, 1, 1, 0, 0, 0))
        info.external_attr = 0o644 << 16
        output.writestr(info, item.read_bytes(), compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
PY

python3 - "$archive.signing-state" <<'PY'
from pathlib import Path
import sys
Path(sys.argv[1]).write_text("unsigned\n", encoding="utf-8")
PY
printf 'Created %s (unsigned)\n' "$archive"
