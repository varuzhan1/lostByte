# Run on Windows from the source tree. Keep the archive local.
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $root=(Get-Location).Path
    $files=Get-ChildItem client/Assets,client/Packages/manifest.json,client/ProjectSettings/ProjectVersion.txt,release/ios,scripts/ios.cjs,scripts/ios.test.cjs,scripts/ios.sh,scripts/release.cjs,scripts/release.test.cjs,scripts/unity.sh,docs/IOS_BUILD.md,licenses -File -Recurse
    New-Item -ItemType Directory -Force builds | Out-Null
    $dest="$root/builds/LiveKiller-iOS-source.zip"
    $temp="$dest.$([guid]::NewGuid()).tmp"
    $archive=[IO.Compression.ZipFile]::Open($temp,'Create')
    try {
        foreach($file in $files){
            $rel=$file.FullName.Substring($root.Length+1).Replace('\','/')
            if($rel -match '^client/Assets/Generated[./]'){continue}
            if($file.Attributes -band [IO.FileAttributes]::ReparsePoint -or $file.Name -match '^\.env|^AuthKey_' -or $file.Extension -notmatch '^\.(cs|mm|shader|json|md|png|svg|xcprivacy|plist|sh|cjs|strings|storyboard|html|txt|example|meta)$'){throw "Unexpected file: $rel"}
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,"livekiller/$rel") | Out-Null
        }
    } finally {$archive.Dispose()}
    $zip=[IO.Compression.ZipFile]::OpenRead($temp)
    try {
        foreach($required in 'client/Assets/Arena.cs','client/Packages/manifest.json','client/ProjectSettings/ProjectVersion.txt','scripts/ios.sh','scripts/ios.cjs','release/ios/config.json','release/ios/app-icon/AppIcon.png'){
            if(!$zip.GetEntry("livekiller/$required")){throw "Missing $required"}
        }
        foreach($entry in $zip.Entries){
            $stream=$entry.Open()
            try {$stream.CopyTo([IO.Stream]::Null)} finally {$stream.Dispose()}
        }
        "Verified $($zip.Entries.Count) entries"
    } finally {$zip.Dispose()}
    [IO.File]::Move($temp,$dest,$true)
} finally {Pop-Location}
