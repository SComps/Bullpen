#!/usr/bin/env bash
set -euo pipefail

# Cross-build Windows x64 package from Linux/macOS (requires Godot 4.7.2 .NET + export templates)
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-godot}"
VERSION="${1:-0.1.0}"

BUILD_DIR="$PROJECT_ROOT/Builds/Windows"
RELEASE_DIR="$PROJECT_ROOT/Releases"
OUT_EXE="$BUILD_DIR/BullPen.exe"

echo "=== BullPen Windows x64 Cross-Build (v$VERSION) ==="
command -v "$GODOT_BIN" >/dev/null 2>&1 || { echo "ERROR: GODOT_BIN ('$GODOT_BIN') not found."; exit 1; }
command -v dotnet >/dev/null 2>&1 || { echo "ERROR: dotnet SDK not found."; exit 1; }
command -v zip >/dev/null 2>&1 || { echo "ERROR: zip utility not found."; exit 1; }

rm -rf "$BUILD_DIR"
mkdir -p "$BUILD_DIR" "$RELEASE_DIR"
touch "$PROJECT_ROOT/Builds/.gdignore" "$RELEASE_DIR/.gdignore"

dotnet build "$PROJECT_ROOT/BullPen.csproj" -c Release
"$GODOT_BIN" --headless --path "$PROJECT_ROOT" --import
"$GODOT_BIN" --headless --path "$PROJECT_ROOT" --export-release "Windows Desktop" "$OUT_EXE"

(cd "$BUILD_DIR" && zip -r "$RELEASE_DIR/BullPen-$VERSION-windows-x64.zip" .)
echo "[OK] Published: $RELEASE_DIR/BullPen-$VERSION-windows-x64.zip"
