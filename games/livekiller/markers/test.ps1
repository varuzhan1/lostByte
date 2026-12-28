param([int]$Iterations = 40)
$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot/../client/Assets/Sensors/SquareTags.cs","$PSScriptRoot/TagChecks.cs"
[TagChecks]::Run($PSScriptRoot,$Iterations)
