param([Parameter(Mandatory)][string]$ExpectedTask,[Parameter(Mandatory)][string]$ActualTask)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\ArtifactPaths.ps1"
Assert-RightpadPathSegment $ExpectedTask
Assert-RightpadPathSegment $ActualTask
if($ExpectedTask -eq $ActualTask){throw 'Expected two distinct tasks'}
$base=Join-Path (Get-RightpadArtifactRoot) 'test-results'
$before="$base\$ExpectedTask\evidence"
$after="$base\$ActualTask\evidence"
$frozen=$null
if(Test-Path -LiteralPath "$base\$ExpectedTask\baseline"){
    $frozen=Get-Content -LiteralPath "$before\matches.json" -Raw -Encoding utf8|ConvertFrom-Json
    $before="$base\$ExpectedTask\baseline"
}
function Assert-Trace([string]$name,[string]$a,[string]$b) {
    if((Get-FileHash -LiteralPath $a).Hash -eq (Get-FileHash -LiteralPath $b).Hash){return}
    $ra=[IO.File]::OpenText($a)
    try {
        $rb=[IO.File]::OpenText($b)
        try {
            for($i=1;;$i++){
                $l=$ra.ReadLine()
                $r=$rb.ReadLine()
                if($l -cne $r){throw "$name line $i expected [$l] actual [$r]"}
                if($null -eq $l){throw "$name bytes differ (check encoding and line endings)"}
            }
        } finally {$rb.Dispose()}
    } finally {$ra.Dispose()}
}
$paths=@(
    foreach($id in '20261222-daily-0103d','20261223-dualgain-04','20261224-mtrial-r15','20261224-mtrial-r16'){"$id\layer.csv"}
    foreach($ext in '.csv','-steps.csv'){
        foreach($profile in '03','01'){
            foreach($gain in 10,15,30){"20261223-dualgain-04\$profile-$gain$ext"}
        }
        "20261224-mtrial-r15\M-15$ext"
        "20261224-mtrial-r16\M-10$ext"
    }
)
foreach($path in $paths){
    if($null -ne $frozen){
        $ref=@($frozen|Where-Object path -eq $path)
        if($ref.Count -ne 1 -or (Get-FileHash -LiteralPath "$before\$path").Hash -ne $ref[0].hash){
            throw "Frozen reference changed: $path"
        }
    }
    Assert-Trace $path "$before\$path" "$after\$path"
    [PSCustomObject]@{path=$path;hash=(Get-FileHash -LiteralPath "$before\$path").Hash}
}
