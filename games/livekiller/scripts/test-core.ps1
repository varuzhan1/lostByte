$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try {
New-Item -ItemType Directory -Force builds | Out-Null
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /out:builds\core.exe client\Assets\Core\Balance.cs client\Assets\Core\Match.cs client\Assets\Core\Mission.cs client\Assets\Core\Zones.cs client\Assets\Core\Body.cs client\Assets\Core\Shop.cs client\Assets\Core\Progress.cs tests\CoreTest.cs tests\StoryTest.cs tests\SurvivalTest.cs
if($LASTEXITCODE){throw 'Compilation failed'}
# The story runs beside the old checks: they do not depend on each other.
$story=Start-Process ./builds/core.exe story -NoNewWindow -PassThru -RedirectStandardOutput builds/story.log -RedirectStandardError builds/story.err
$null=$story.Handle
& ./builds/core.exe core
$core=$LASTEXITCODE
$story.WaitForExit()
Get-Content builds/story.log,builds/story.err
if($core -or $story.ExitCode){throw 'Core tests failed'}

} finally {Pop-Location}
