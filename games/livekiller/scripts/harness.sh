#!/usr/bin/env bash
# Compiles the real client code with tests/harness/UnityStub.cs and runs it: bash scripts/harness.sh play|audio|duel|export FILE
# Needs the .NET 8 desktop runtime and the MIT compiler package Microsoft.Net.Compilers.Toolset 4.11.0 unpacked in builds/tools/roslyn.
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet="${DOTNET:-/c/Program Files/dotnet/dotnet}"
csc=builds/tools/roslyn/tasks/netcore/bincore/csc.dll
[ -f "$csc" ] || { echo "Compiler missing: see scripts/harness.sh" >&2; exit 2; }
out=builds/harness; mkdir -p "$out"
if [ ! -f "$out/refs.rsp" ]; then
  base="$(dirname "$dotnet")/shared"
  for d in "$base"/Microsoft.NETCore.App/8.0.* "$base"/Microsoft.WindowsDesktop.App/8.0.*; do
    for f in "$d"/System*.dll "$d"/Microsoft.Win32*.dll "$d"/mscorlib.dll "$d"/netstandard.dll; do
      case "$f" in *.Native.dll|*'*'*) continue;; esac
      if [ -f "$f" ]; then echo "$f"; fi
    done
  done | { cygpath -w -f - 2>/dev/null || cat; } | sed 's/.*/-r:"&"/' > "$out/refs.rsp"
fi
new=$(find client/Assets tests/harness scripts/harness.sh -newer "$out/Harness.dll" \( -name '*.cs' -o -name '*.sh' \) 2>/dev/null | head -1 || true)
if [ ! -f "$out/Harness.dll" ] || [ -n "$new" ]; then
  find client/Assets -name '*.cs' -not -path '*/Editor/*' | sed 's/.*/"&"/' > "$out/src.rsp"
  "$dotnet" "$csc" -nologo -langversion:9 -nowarn:0649,0169,0414,1701,1702,8632 -t:exe -out:"$out/Harness.dll" @"$out/refs.rsp" @"$out/src.rsp" tests/harness/UnityStub.cs tests/harness/Harness.cs
  echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"8.0.0"}}}' > "$out/Harness.runtimeconfig.json"
fi
exec "$dotnet" "$out/Harness.dll" "$@"
