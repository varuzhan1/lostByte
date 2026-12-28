#!/usr/bin/env bash
# Sends the Xcode project made by Unity on this computer to a draft release (visible only to people with write access),
# so the hosted Mac needs no Unity account: bash scripts/cloud.sh stamp|send
#   stamp  prints what the export was made from; the workflow compares it with its own checkout
#   send   checks that builds/ios is fresh, packs and uploads it
set -euo pipefail
trap 'echo "cloud.sh stopped at line $LINENO" >&2' ERR
cd "$(dirname "$0")/.."
stamp(){
  git ls-tree HEAD client/ release/ios/config.json release/ios/PrivacyInfo.xcprivacy release/ios/OrbitLaunch.storyboard \
    release/ios/app-icon/ release/ios/en.lproj/ release/ios/ru.lproj/ | awk '{print $3,$4}'
}
draft=livekiller-xcode-project
case "${1:-}" in
  stamp) stamp;;
  send)
    inputs=(client release/ios/config.json release/ios/PrivacyInfo.xcprivacy release/ios/OrbitLaunch.storyboard release/ios/app-icon release/ios/en.lproj release/ios/ru.lproj)
    [ -z "$(git status --porcelain -- "${inputs[@]}")" ] || { echo "Commit the changes of the game first" >&2; exit 1; }
    grep -q "Build Finished, Result: Success" builds/IOS.log || { echo "Run unity.ps1 -Task IOS first" >&2; exit 1; }
    newer=$(git ls-files -- "${inputs[@]}" | while read -r f; do if [ "$f" -nt builds/IOS.log ]; then echo "$f"; fi; done)
    [ -z "$newer" ] || { echo "The export is older than: $newer" >&2; exit 1; }
    stamp > builds/ios/source.txt
    tar -C builds -czf builds/xcode.tgz ios
    gh release view "$draft" >/dev/null 2>&1 || gh release create "$draft" --draft --title "Xcode project for the hosted Mac" --notes "Internal build input. Do not publish."
    [ "$(gh release view "$draft" --json isDraft --jq .isDraft)" = true ] || { echo "The release is public: stop" >&2; exit 1; }
    gh release upload "$draft" builds/xcode.tgz --clobber
    ls -la builds/xcode.tgz;;
  *) echo "Usage: bash scripts/cloud.sh stamp|send" >&2; exit 2;;
esac
