#!/usr/bin/env bash
set -euo pipefail

for cmd in cmake ninja g++ protoc; do
  command -v "$cmd" >/dev/null || { echo "missing: $cmd"; exit 1; }
done

echo "=== Toolchain Versions ==="
cmake --version | head -n 1
ninja --version
g++ --version | head -n 1
protoc --version
