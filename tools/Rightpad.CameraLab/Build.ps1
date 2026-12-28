[CmdletBinding()]
param(
    [string]$Task = ((Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-camera-lab'),
    [string]$Engine = '',
    [switch]$Visual,
    [switch]$Endurance
)
$ErrorActionPreference = 'Stop'
$tools = Split-Path $PSScriptRoot -Parent
if (!$Engine) {
    $Engine = (Get-Command 'Godot_v4.7.2-stable_win64.exe' -CommandType Application).Source
}
if (!$Engine -or !(Test-Path -LiteralPath $Engine -PathType Leaf)) { throw 'Godot 4 standard Windows binary required.' }
$Engine = (Resolve-Path -LiteralPath $Engine).Path
$work = & (Join-Path $tools 'Invoke-Development.ps1') -Action NewTask -Task $Task
$dest = Join-Path $work 'candidate\CameraLab'
if (Test-Path -LiteralPath $dest) {throw "Use a fresh task name. Existing candidate: $dest"}
$null = New-Item -ItemType Directory -Path $dest
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'scene') -Destination $dest -Recurse
[IO.File]::WriteAllText((Join-Path $dest 'engine.txt'), $Engine)
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $dest 'Rightpad.CameraLab.exe'
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warnaserror+ "/out:$exe" (Join-Path $PSScriptRoot 'Guardian.cs')
if ($LASTEXITCODE) { throw 'CameraLab guardian build failed' }
Write-Output $exe
Get-ChildItem -LiteralPath $dest -File -Recurse | Get-FileHash | Export-Csv -LiteralPath (Join-Path $work 'evidence\build.csv') -NoTypeInformation -Encoding utf8
Get-FileHash -LiteralPath $Engine | Export-Csv -LiteralPath (Join-Path $work 'evidence\engine.csv') -NoTypeInformation -Encoding utf8
$cases = @('smoke','stall')
if ($Visual -or $Endurance) { $cases += 'visual' }
foreach ($case in $cases) {
    $arg = if ($Endurance -and $case -eq 'visual') { '--lab-endurance' } else { "--lab-$case" }
    $p = Start-Process -FilePath $exe -WorkingDirectory $dest -ArgumentList $arg -WindowStyle Hidden -Wait -PassThru
    $dir = Join-Path $work "evidence\$case"
    Get-Content -LiteralPath (Join-Path $dir 'guardian.log') -Encoding utf8
    if ($p.ExitCode -ne 0) {
        Get-Content -LiteralPath (Join-Path $dir 'godot.log') -Tail 30 -Encoding utf8 -ErrorAction SilentlyContinue
        throw "Lab test failed: $case ($($p.ExitCode))"
    }
    if ($case -ne 'stall' -and (Select-String -LiteralPath (Join-Path $dir 'godot.log') -Pattern 'SCRIPT ERROR|^ERROR:')) {
        throw "Engine errors in $dir"
    }
    $takes = @(Get-ChildItem -LiteralPath $dir -Directory -Filter 'take-*')
    if ($case -eq 'visual' -and $takes.Count -ne (15 + [int]$Endurance.IsPresent)) {throw 'Missing scene take'}
    if ($takes.Count) {
        $takes | ForEach-Object {
            $takeName = $_.Name
            & (Join-Path $PSScriptRoot 'Measure-Take.ps1') -Directory $_.FullName |
                Select-Object @{Name='Take'; Expression={$takeName}}, *
        } | Export-Csv -LiteralPath (Join-Path $dir 'verified.csv') -NoTypeInformation -Encoding utf8
    }
}
