param([ValidateSet('Prepare','Android','IOS','Smoke','Shots','Preview')]$Task='Prepare',[string]$Editor=$env:UNITY_EDITOR)
$ErrorActionPreference='Stop'
if(!$Editor){$Editor="C:\Program Files\Unity\Hub\Editor\6000.3.0f1\Editor\Unity.exe"}
if(!(Test-Path -LiteralPath $Editor)){throw "Unity Editor missing. Set UNITY_EDITOR to Unity.exe"}
$root=(Resolve-Path "$PSScriptRoot/..").Path
New-Item -ItemType Directory -Force "$root/builds" | Out-Null
$arguments=@('-batchmode','-projectPath',('"{0}\client"' -f $root),'-logFile',('"{0}\builds\{1}.log"' -f $root,$Task),'-executeMethod',"BuildArena.$Task")
if($Task -ne 'Smoke'){$arguments+='-quit'}
if($Task -eq 'Android'){$arguments+=@('-buildTarget','Android')}
if($Task -in 'Shots','Preview'){$arguments+=@('-buildTarget','Win64')}
if($Task -eq 'IOS'){$arguments+=@('-buildTarget','iOS')}
$process=Start-Process -FilePath $Editor -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
if($process.ExitCode){throw "Failed. Check builds/$Task.log"}
