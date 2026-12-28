# Optional cross-check in PowerShell 7 with Roslyn available.
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try {
    Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.CSharp.dll"
    $files=Get-ChildItem client/Assets -Recurse -Filter *.cs
    foreach($file in $files){
        $s=[IO.File]::ReadAllText($file.FullName)
        foreach($platform in @("UNITY_ANDROID","UNITY_IOS","UNITY_IOS`n#define UNITY_EDITOR","UNITY_EDITOR")){
            $tree=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText("#define $platform`n"+$s)
            foreach($errorItem in $tree.GetDiagnostics()){throw "$($file.Name) $errorItem"}
        }
    }
    Write-Output "Roslyn syntax OK: $($files.Count) files x 4 configurations"
    foreach($f in 'release/ios/OrbitLaunch.storyboard','release/ios/PrivacyInfo.xcprivacy','release/ios/signing/ExportOptions.plist'){
        $xml=[xml][IO.File]::ReadAllText((Resolve-Path $f).Path)
        if(!$xml.DocumentElement){throw "Invalid XML $f"}
    }
    Add-Type -Path ./client/Assets/TouchLayout.cs,./tests/TouchChecks.cs
    if([TouchChecks]::Main() -ne 432){throw 'Layout count'}
    & node scripts/ios.cjs validate-ios-project
    if($LASTEXITCODE){throw 'Source checks failed'}
    & node --test scripts/ios.test.cjs
    if($LASTEXITCODE){throw 'Pipeline tests failed'}
} finally { Pop-Location }
