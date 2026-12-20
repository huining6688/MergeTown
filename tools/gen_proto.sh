#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROTO_DIR="$ROOT_DIR/proto"
CPP_OUT="$ROOT_DIR/server/src/protocol/generated"
CSHARP_OUT="$ROOT_DIR/Assets/_Project/Scripts/Network/Generated"

echo "protoc: $(protoc --version)"

mkdir -p "$CPP_OUT" "$CSHARP_OUT"

protoc -I "$PROTO_DIR" \
  --cpp_out="$CPP_OUT" \
  "$PROTO_DIR/merge_town.proto"

protoc -I "$PROTO_DIR" \
  --csharp_out="$CSHARP_OUT" \
  "$PROTO_DIR/merge_town.proto"

echo "C++ generated:    $CPP_OUT"
echo "C# generated:     $CSHARP_OUT"
