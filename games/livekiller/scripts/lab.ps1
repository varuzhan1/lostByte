param([switch]$Check)
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try{
    New-Item -ItemType Directory -Force builds | Out-Null
    & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe /out:builds\OfflineLab.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll client\Assets\Core\Balance.cs client\Assets\Core\Match.cs client\Assets\Core\Sense.cs tools\DesktopLab.cs
    if($LASTEXITCODE){throw 'Compilation failed'}
    if($Check){
        $p=Start-Process -FilePath .\builds\OfflineLab.exe -ArgumentList 'menu.png','match.png' -WorkingDirectory (Resolve-Path ./builds).Path -WindowStyle Hidden -Wait -PassThru
        if($p.ExitCode){throw 'Simulation failed'}
    } else {& .\builds\OfflineLab.exe}
} finally {Pop-Location}
