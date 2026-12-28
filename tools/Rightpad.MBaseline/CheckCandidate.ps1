param([Parameter(Mandatory)][string]$Candidate,[Parameter(Mandatory)][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\ArtifactPaths.ps1"
Assert-RightpadPathSegment $Candidate
Assert-RightpadPathSegment $Task
$base=Get-RightpadArtifactRoot
$results="$base\test-results"
$f1="$results\20261224-m-light-f1"
$dir="$results\$Candidate\candidate\Release"
$dll="$dir\Rightpad.Receiver.dll"
$r14="$results\20261224-mtrial-r14\candidate\Release\Rightpad.Receiver.dll"
if(Test-Path -LiteralPath "$results\$Task"){throw 'Choose a new verification task'}
if((Get-FileHash "$f1\manifest.json").Hash -ne '426BC782A33257C0458C34928B923ABB3E7BDA52B62F9AED4987166B99DC5B1D'){throw 'F1 manifest changed'}
foreach($item in (Get-Content "$f1\manifest.json" -Raw -Encoding utf8|ConvertFrom-Json)){
    if((Get-FileHash -LiteralPath "$f1\$($item.file)").Hash -ne $item.sha256){throw $item.file}
}
if((Get-FileHash $r14).Hash -ne '742A7E0B3076D1005B9EE428756EA66EABE509C4F11215A8B8642CCC61FBEF2B'){throw 'Wrong r14 P'}
$pin=(Get-FileHash $dll).Hash
$index=Get-Content "$results\$Candidate\evidence\candidate.json" -Raw -Encoding utf8 | ConvertFrom-Json
$testBin="$base\builds\windows\$Candidate\Rightpad.Receiver.Tests\bin\Release\net10.0-windows"
if(($index|Where-Object path -eq 'Rightpad.Receiver.dll').sha256 -ne $pin -or
   (Get-FileHash "$testBin\Rightpad.Receiver.dll").Hash -ne $pin){throw 'Candidate identity'}
$r=& "$PSScriptRoot\..\Invoke-Development.ps1" -Action NewTask -Task $Task
$e="$r\evidence"
Get-FileHash $dll,$r14,"$f1\manifest.json"|ConvertTo-Json|Set-Content "$e\sources.json" -Encoding utf8
$project=(New-Item -ItemType Directory "$r\probe").FullName
foreach($f in 'Baseline.csproj','Program.cs','Cases.cs','Candidate.cs','CheckCandidate.ps1'){
    Copy-Item -LiteralPath "$PSScriptRoot\$f" -Destination $project
}
# Only the archived F2 assembly predates the configurable clock.
$legacyF2=$pin -eq '6261AE3D23A22024D47485C61666FE8CF49FAA2E0D457674B467A578291F35D3'
dotnet build "$project\Baseline.csproj" -c Release -p:CheckCandidate=true -p:LegacyF2=$legacyF2 -p:ReferenceReceiver="$dll" -o "$r\runner" | Tee-Object "$e\build.log"
if($LASTEXITCODE -or (Get-FileHash "$r\runner\Rightpad.Receiver.dll").Hash -ne $pin){throw 'Probe binding'}
dotnet "$r\runner\Rightpad.Receiver.Tests.dll" $dir "$f1\inputs" $e $script:RightpadSourceRoot $f1 $r14 2>&1 | Tee-Object "$e\compare.log"
if($LASTEXITCODE -or @(Select-String -Path "$e\compare.log" -Pattern '^MATCH ').Count -ne 18){throw 'Candidate comparison failed'}
if(!$legacyF2 -and @(Select-String -Path "$e\compare.log" -Pattern '^PASS M500 gain=(10|15) cases=131 ').Count -ne 2){throw '500 Hz coverage failed'}
"PASS $Candidate $pin" | Tee-Object "$e\passed.txt"
