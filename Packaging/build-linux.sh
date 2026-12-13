#!/usr/bin/env bash
set -euo pipefail

# Native Linux build & publish script for BullPen Computer Room (requires Godot 4.7.2 .NET + .NET 8 SDK)
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-godot}"
VERSION="${1:-0.1.0}"

BUILD_DIR="$PROJECT_ROOT/Builds/Linux"
RELEASE_DIR="$PROJECT_ROOT/Releases"
OUT_BIN="$BUILD_DIR/BullPen.x86_64"

echo "=== BullPen Linux x64 Native Build (v$VERSION) ==="
command -v "$GODOT_BIN" >/dev/null 2>&1 || { echo "ERROR: GODOT_BIN ('$GODOT_BIN') not found."; exit 1; }
command -v dotnet >/dev/null 2>&1 || { echo "ERROR: dotnet SDK not found."; exit 1; }

rm -rf "$BUILD_DIR"
mkdir -p "$BUILD_DIR" "$RELEASE_DIR"
touch "$PROJECT_ROOT/Builds/.gdignore" "$RELEASE_DIR/.gdignore"

dotnet build "$PROJECT_ROOT/BullPen.csproj" -c Release
"$GODOT_BIN" --headless --path "$PROJECT_ROOT" --import
"$GODOT_BIN" --headless --path "$PROJECT_ROOT" --export-release "Linux" "$OUT_BIN"
chmod +x "$OUT_BIN"

cat > "$BUILD_DIR/run-bullpen.sh" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
SOURCE="${BASH_SOURCE[0]}"
while [ -L "$SOURCE" ]; do
    DIR="$(cd -P "$(dirname "$SOURCE")" && pwd)"
    SOURCE="$(readlink "$SOURCE")"
    [[ "$SOURCE" != /* ]] && SOURCE="$DIR/$SOURCE"
done
SCRIPT_DIR="$(cd -P "$(dirname "$SOURCE")" && pwd)"
cd "$SCRIPT_DIR"
exec "$SCRIPT_DIR/BullPen.x86_64" "$@"
EOF
chmod +x "$BUILD_DIR/run-bullpen.sh"

STAGE="$RELEASE_DIR/_stage_linux"
rm -rf "$STAGE"
mkdir -p "$STAGE/BullPen-$VERSION-linux-x64"
cp -a "$BUILD_DIR"/. "$STAGE/BullPen-$VERSION-linux-x64/"
tar -czf "$RELEASE_DIR/BullPen-$VERSION-linux-x64.tar.gz" -C "$STAGE" "BullPen-$VERSION-linux-x64"
rm -rf "$STAGE"

echo "[OK] Published: $RELEASE_DIR/BullPen-$VERSION-linux-x64.tar.gz"
