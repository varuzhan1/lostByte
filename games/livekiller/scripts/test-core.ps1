$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot/.."
try {
New-Item -ItemType Directory -Force builds | Out-Null
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /out:builds\core.exe client\Assets\Core\Balance.cs client\Assets\Core\Match.cs client\Assets\Core\Sense.cs client\Assets\Core\Mission.cs client\Assets\Core\Zones.cs client\Assets\Core\Body.cs client\Assets\Core\Shop.cs client\Assets\Core\Progress.cs client\Assets\Core\Life.cs client\Assets\Core\Deals.cs client\Assets\Core\Journal.cs tests\CoreTest.cs tests\StoryTest.cs tests\SurvivalTest.cs tests\LifeTest.cs tests\PolishTest.cs tests\SenseTest.cs
if($LASTEXITCODE){throw 'Compilation failed'}
# The story runs beside the old checks: they do not depend on each other.
$story=Start-Process ./builds/core.exe story -NoNewWindow -PassThru -RedirectStandardOutput builds/story.log -RedirectStandardError builds/story.err
$null=$story.Handle
$more=foreach($part in 'life','survival','polish'){$p=Start-Process ./builds/core.exe $part -NoNewWindow -PassThru -RedirectStandardOutput "builds/$part.log" -RedirectStandardError "builds/$part.err";$null=$p.Handle;$p}
& ./builds/core.exe core
$core=$LASTEXITCODE
$story.WaitForExit()
$more|ForEach-Object{$_.WaitForExit()}
Get-Content builds/polish.log,builds/polish.err,builds/life.log,builds/life.err,builds/survival.log,builds/survival.err
Get-Content builds/story.log,builds/story.err
if($core -or $story.ExitCode -or ($more|Where-Object ExitCode)){throw 'Core tests failed'}

} finally {Pop-Location}
