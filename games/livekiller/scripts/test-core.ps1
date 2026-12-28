$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try {
New-Item -ItemType Directory -Force builds | Out-Null
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /out:builds\core.exe client\Assets\Core\Balance.cs client\Assets\Core\Match.cs tests\CoreTest.cs
if($LASTEXITCODE){throw 'Compilation failed'}
& ./builds/core.exe
if($LASTEXITCODE){throw 'Core tests failed'}

} finally {Pop-Location}
