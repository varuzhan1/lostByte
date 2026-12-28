# The owner's version on a computer: the local duel server and the game. Build it first: ./scripts/unity.ps1 -Task Preview
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
$game="$root/builds/preview/LiveKillerPreview.exe"
if(!(Test-Path -LiteralPath $game)){throw 'Build the preview first: ./scripts/unity.ps1 -Task Preview'}
function Up {try{(Invoke-RestMethod http://127.0.0.1:8787/health -TimeoutSec 2).status -eq 'up'}catch{$false}}
if(!(Up)){
    $java="$HOME/.jdks/openjdk-22/bin/javaw.exe"; if(!(Test-Path -LiteralPath $java)){$java='javaw'}
    $jar="$root/builds/server/arena-preview.jar"
    New-Item -ItemType Directory -Force "$root/builds/server" | Out-Null
    if(!(Test-Path -LiteralPath $jar)){Copy-Item "$root/backend/target/arena-0.1.0.jar" $jar}
    Start-Process -FilePath $java -ArgumentList '-jar',('"{0}"' -f $jar),'--server.address=127.0.0.1','--server.port=8787'
    for($i=0;$i -lt 60 -and !(Up);$i++){Start-Sleep -Milliseconds 500}
    if(!(Up)){throw 'The duel server has not started'}
}
Start-Process -FilePath $game -ArgumentList '-screen-width','1434','-screen-height','660','-screen-fullscreen','0'
