#!/usr/bin/env bash
# Builds Sources/LayoutKeys.swift (Foundation only) with tests/keys-main.swift and runs it. Needs swiftc (macOS CLT or Swift for Linux).
set -euo pipefail
cd "$(dirname "$0")/.."
T="${TMPDIR:-/tmp}/smartumswitch-keys-test"; mkdir -p "$T"
cp tests/keys-main.swift "$T/main.swift"   # top-level code must live in a file called main.swift
LD=(); [ "$(uname)" = Linux ] && LD=(-use-ld=lld)   # Swift for Linux: gold may be missing
swiftc -swift-version 5 -O "${LD[@]+"${LD[@]}"}" Sources/LayoutKeys.swift "$T/main.swift" -o "$T/keystest"
"$T/keystest"
