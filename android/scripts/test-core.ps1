$ErrorActionPreference = 'Stop'
$triRoot = Split-Path $PSScriptRoot -Parent
$triOutput = Join-Path $triRoot 'build/core-tests'
New-Item -ItemType Directory -Path $triOutput -Force | Out-Null
$clockJava=Join-Path $triRoot 'app/src/main/java/com/tritime/app'
$clockSourceFiles=@('TimeEngine.java','ClockCity.java','CivilRules.java','ClockDirectory.java','CompactWidgetMetadata.java') | ForEach-Object { Join-Path $clockJava $_ }
$clockTests=@('TimeEngineSelfTest','CompactWidgetMetadataSelfTest','CityBoundariesSelfTest','ClockDirectorySelfTest')
$clockSourceFiles+=@($clockTests | ForEach-Object { Join-Path $triRoot ('tests/'+$_+'.java') })
& javac -encoding UTF-8 -d $triOutput $clockSourceFiles
if ($LASTEXITCODE -ne 0) { throw 'Java clock test compilation failed' }
foreach ($clockTest in $clockTests) {
    & java -cp $triOutput ('com.tritime.app.'+$clockTest) (Join-Path $triRoot '..\shared\clock-data\cities.tsv')
    if ($LASTEXITCODE -ne 0) { throw ($clockTest+' failed') }
}
