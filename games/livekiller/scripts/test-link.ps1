# Requires PowerShell 7.4+ and the built JAR. Use a free loopback port.
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try {
    $jar=(Resolve-Path backend/target/arena-0.1.0.jar).Path
    $local=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    $local.Start()
    $port=$local.LocalEndpoint.Port
    $local.Stop()
    $src=[IO.File]::ReadAllText((Resolve-Path client/Assets/Net/Link.cs)).Replace(':8787',":$port")
    $source="$PWD/builds/Link-test.cs"
    New-Item -ItemType Directory -Force builds | Out-Null
    [IO.File]::WriteAllText($source,$src)
    Add-Type -Path $source,(Resolve-Path tests/NetHarness.cs).Path
    $java=if(Test-Path "$HOME/.jdks/openjdk-22/bin/java.exe"){"$HOME/.jdks/openjdk-22/bin/java.exe"}else{"java"}
    $server=Start-Process -FilePath $java -ArgumentList "-jar `"$jar`" --server.address=127.0.0.1 --server.port=$port" -WindowStyle Hidden -PassThru
    for($i=0;$i -lt 60;$i++){
        if($server.HasExited){throw 'Server stopped'}
        try {if((Invoke-RestMethod "http://127.0.0.1:$port/health" -NoProxy -TimeoutSec 1).status -eq 'up'){break}}catch{}
        Start-Sleep -Milliseconds 500
    }
    [NetHarness]::Test()
    'Link OK: two C# guests, charge, shot, reconnect, winner, rematch'
} finally {
    if($server -and !$server.HasExited){Stop-Process -Id $server.Id}
    Pop-Location
}
