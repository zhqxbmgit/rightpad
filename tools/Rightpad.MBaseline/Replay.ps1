param([Parameter(Mandatory)][string]$SourceTask,[Parameter(Mandatory)][string]$Task,
      [string]$FingerArchive='')
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\ArtifactPaths.ps1"
Assert-RightpadPathSegment $SourceTask
Assert-RightpadPathSegment $Task
$base=Get-RightpadArtifactRoot
$src="$base\test-results\$SourceTask"
if(Test-Path -LiteralPath "$base\test-results\$Task"){throw 'Use a fresh output task'}
$r=& "$PSScriptRoot\..\Invoke-Development.ps1" -Action NewTask -Task $Task
$e="$r\evidence"
$project=(New-Item -ItemType Directory "$r\probe").FullName
foreach($f in 'Baseline.csproj','Program.cs','Cases.cs','Replay.ps1'){
    Copy-Item -LiteralPath "$PSScriptRoot\$f" -Destination $project
}
if((Get-FileHash "$src\evidence\pins.txt").Hash -ne 'DB81CF2FA8AF8600883959D354A0C545FC7D7FC227DE6EB5F54C415FF392927D'){throw 'Assembly pins changed'}
$pin=Get-Content "$src\evidence\pins.txt"
if($pin.Count -ne 4){throw 'Expected four sources'}
$inputDir="$src\inputs"
if((Get-FileHash "$inputDir\reference.bin").Hash -ne 'B1192F8540F580CFB0FCA1570C93959E75319BEB4DB63344A96C4C206110B2D0'){throw 'Reference changed'}
$daily="$src\sealed\20261223-dualgain-04\Rightpad.Receiver.dll"
dotnet build "$project\Baseline.csproj" -c Release -p:ReferenceReceiver="$daily" -o "$r\runner" | Tee-Object "$e\build.log"
if($LASTEXITCODE){throw 'Probe build failed'}
$cases="$inputDir\cases.jsonl"
foreach($line in $pin){
    $id,$dll,$test=$line.Split(' ')
    $dir="$src\sealed\$id"
    if((Get-FileHash "$dir\Rightpad.Receiver.dll").Hash -ne $dll -or
       (Get-FileHash "$dir\Rightpad.Receiver.Tests.dll").Hash -ne $test){throw $id}
    $run="$r\runner-$id"
    Copy-Item -LiteralPath "$r\runner" -Destination $run -Recurse
    Copy-Item -LiteralPath "$dir\Rightpad.Receiver.dll" -Destination $run
    $runner="$run\Rightpad.Receiver.Tests.dll"
    if($FingerArchive -and $id -eq '20261223-dualgain-04'){
        dotnet $runner prepare $FingerArchive "$e\reimport.jsonl"
        if($LASTEXITCODE -or (Get-FileHash "$e\reimport.jsonl").Hash -ne (Get-FileHash $cases).Hash){throw 'Input import'}
    }
    if((Get-FileHash $cases).Hash -ne 'C760887F0253B9CDD5E102D764FB3176AE82C33880C404A80C0B2E15CD0C5390'){throw 'Frozen cases changed'}
    $modes=@(switch($id){
        '20261222-daily-0103d' {}
        '20261223-dualgain-04' {'03-10','03-15','03-30','01-10','01-15','01-30'}
        '20261224-mtrial-r15' {'M-15'}
        '20261224-mtrial-r16' {'M-10'}
        default {throw $id}
    })
    dotnet $runner $dir $inputDir "$e\$id" $script:RightpadSourceRoot @modes 2>&1 | Tee-Object "$e\$id.log"
    if($LASTEXITCODE){throw "Replay failed $id"}
    if((Get-FileHash "$e\$id\layer.csv").Hash -ne 'C9BA1C4A0DEC5C4E3000356A73D49ED6D90E540BD41D220ADDC881A5676596F8'){throw "Reference residual mismatch $id"}
}
Get-FileHash "$inputDir\*" |ConvertTo-Json|Set-Content "$e\inputs.json"
