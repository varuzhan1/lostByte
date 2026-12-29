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
  "$dotnet" "$csc" -nologo -langversion:9 -define:LK_HARNESS -nowarn:0649,0169,0414,1701,1702,8632 -t:exe -out:"$out/Harness.dll" @"$out/refs.rsp" @"$out/src.rsp" tests/harness/UnityStub.cs tests/harness/Harness.cs
  echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"8.0.0"}}}' > "$out/Harness.runtimeconfig.json"
fi
if [ "${1:-}" = user ]; then
  # The program of the player is compiled without the doubles of the camera. Nothing of them may be left in it.
  "$dotnet" "$csc" -nologo -langversion:9 -nowarn:0649,0169,0414,1701,1702,8632 -t:library -out:"$out/User.dll" @"$out/refs.rsp" @"$out/src.rsp" tests/harness/UnityStub.cs
  # Texts are kept as UTF-16: without the zero bytes both names and texts are found.
  tr -d '\0' < "$out/User.dll" > "$out/user.txt"
  for word in set_Stand set_Simulated ArenaHall; do
    if grep -aq "$word" "$out/user.txt"; then echo "The user build still has $word"; exit 1; fi
  done
  tr -d '\0' < "$out/Harness.dll" | grep -aq ArenaHall || { echo "The check of the user build cannot see texts"; exit 1; }
  grep -aq set_Stand "$out/Harness.dll" || { echo "The check of the user build looks for a wrong name"; exit 1; }
  grep -rn "без камеры\|without camera\|without the camera" client/Assets --include=*.cs | grep -v "^client/Assets/\(Capture\|Preview\)" | grep '"' && { echo "A text about playing without the camera"; exit 1; }
  echo "user build: no camera-free mode"; exit 0
fi
exec "$dotnet" "$out/Harness.dll" "$@"
