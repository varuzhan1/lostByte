param([ipaddress]$BindAddress = '127.0.0.1', [switch]$Build, [switch]$Offline)
$ErrorActionPreference = 'Stop'
$oldJava = $env:JAVA_HOME
Push-Location $PSScriptRoot
try {
    if (Test-Path "$HOME/.jdks/openjdk-22/bin/java.exe") { $env:JAVA_HOME = "$HOME/.jdks/openjdk-22" }
    $java = if ($env:JAVA_HOME) { "$env:JAVA_HOME/bin/java.exe" } else { "java" }
    if ($Build -or !(Test-Path 'target/arena-0.1.0.jar')) {
        $options = @('-ntp','package')
        if ($Offline) { $options += '-o' }
        & ../../../mvnw.cmd @options
        if ($LASTEXITCODE) { throw "Maven failed" }
        if ($Build) { return }
    }
    & $java -jar target/arena-0.1.0.jar "--server.address=$BindAddress"
} finally {
    $env:JAVA_HOME = $oldJava
    Pop-Location
}
