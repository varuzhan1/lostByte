#!/usr/bin/env bash
# The steps on a hosted Mac outside GitHub, see codemagic.yaml: bash scripts/mac.sh check|project|archive|upload
set -euo pipefail
cd "$(dirname "$0")/.."
work="${CM_BUILD_DIR:-$PWD}/../shotzone-work"; mkdir -p "$work"; work="$(cd "$work" && pwd)"
number=$((${NUMBER_BASE:?} + ${BUILD_NUMBER:?}))
archive="$work/ShotZone.xcarchive"
withkey(){      # the Apple key exists as a file only while the command runs
  local key="$work/asc.p8" code=0
  (umask 077; printf '%s\n' "$ASC_KEY_P8" > "$key")
  ASC_KEY_PATH="$key" "$@" || code=$?
  rm -f "$key"; return $code
}
api(){ curl -fsSL --retry 3 -H "Authorization: Bearer $GH_PROJECT_TOKEN" -H "X-GitHub-Api-Version: 2022-11-28" "$@"; }
case "${1:-}" in
  check)
    for name in APPLE_TEAM_ID ASC_KEY_ID ASC_ISSUER_ID ASC_KEY_P8 GH_PROJECT_TOKEN; do test -n "${!name:-}" || { echo "The variable $name is missing in the group shotzone"; exit 1; }; done
    node -e "const no=require('./scripts/release.cjs').testflightBlockers();if(no.length){console.error('TestFlight is blocked:\n - '+no.join('\n - '));process.exit(1);}"
    withkey node scripts/release.cjs check-key
    xcodebuild -version; echo "Build number $number";;
  project)
    repo=https://api.github.com/repos/varuzhan1/lostByte/releases
    id=$(api "$repo?per_page=100" | node -e "let s='';process.stdin.on('data',d=>s+=d).on('end',()=>{const r=JSON.parse(s).find(r=>r.draft&&r.tag_name==='livekiller-xcode-project');const a=r&&r.assets.find(a=>a.name==='xcode.tgz');if(!a){console.error('The draft with the project is not visible to this token');process.exit(1);}console.log(a.id);})")
    api -H "Accept: application/octet-stream" -o "$work/xcode.tgz" "$repo/assets/$id"
    mkdir -p builds; tar -C builds -xzf "$work/xcode.tgz"
    bash scripts/cloud.sh stamp | diff - <(tr -d '\r' < builds/ios/source.txt) || { echo "The project was exported from other sources: run scripts/cloud.sh send"; exit 1; }
    /usr/libexec/PlistBuddy -c "Set :CFBundleVersion $number" builds/ios/Info.plist
    project=builds/ios/Unity-iPhone.xcodeproj/project.pbxproj
    # The old linker and the Swift libraries of ARKit: see the same step in livekiller-ios.yml.
    sed -i '' -e "s/CURRENT_PROJECT_VERSION = [0-9.]*;/CURRENT_PROJECT_VERSION = $number;/" -e '/^[[:space:]]*"-ld64",$/d' -e 's/= "-ld64";/= "";/' \
      -e 's#$(TOOLCHAIN_DIR)/usr/lib/swift#$(DEVELOPER_DIR)/Toolchains/XcodeDefault.xctoolchain/usr/lib/swift#g' "$project"
    if grep -n -- '-ld64' "$project"; then echo 'The old linker is still selected'; exit 1; fi
    find builds/ios -name '*.sh' -exec chmod +x {} +
    xcrun --sdk iphoneos clang -x objective-c++ -std=c++17 -fobjc-arc -fmodules -arch arm64 -miphoneos-version-min=17.0 -Wall -fsyntax-only client/Assets/Plugins/iOS/Handset.mm client/Assets/Plugins/iOS/Foot.mm;;
  archive)
    target=(-project builds/ios/Unity-iPhone.xcodeproj)
    test ! -d builds/ios/Unity-iPhone.xcworkspace || target=(-workspace builds/ios/Unity-iPhone.xcworkspace)
    xcodebuild "${target[@]}" -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' \
      -archivePath "$archive" CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" archive
    plist="$(ls -d "$archive"/Products/Applications/*.app)/Info.plist"
    value(){ /usr/libexec/PlistBuddy -c "Print $1" "$plist"; }
    test "$(value CFBundleIdentifier)" = "$(node -p "require('./release/ios/config.json').bundleId")"
    test "$(value CFBundleShortVersionString)" = "$(node -p "require('./release/ios/config.json').version")"
    test "$(value CFBundleVersion)" = "$number"
    ls "$archive/dSYMs";;
  upload)
    options="$work/ExportOptions.plist"
    sed "s/LK_TEAM_PLACEHOLDER/$APPLE_TEAM_ID/" release/ios/signing/ExportOptions.plist > "$options"
    /usr/libexec/PlistBuddy -c 'Set :destination upload' "$options"
    withkey xcodebuild -exportArchive -archivePath "$archive" -exportOptionsPlist "$options" -exportPath "$work/export" \
      -allowProvisioningUpdates -authenticationKeyPath "$work/asc.p8" -authenticationKeyID "$ASC_KEY_ID" -authenticationKeyIssuerID "$ASC_ISSUER_ID"
    echo "Build $number is uploaded";;
  *) echo "Usage: bash scripts/mac.sh check|project|archive|upload" >&2; exit 2;;
esac
