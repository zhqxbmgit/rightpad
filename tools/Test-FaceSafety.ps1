param(
    [Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-safety-r[1-9][0-9]*$')][string]$Task,
    [switch]$BuildOnly
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot
if ($root -ine 'C:\rightpad-artifacts' -or $args.Count) { throw 'Local fixture only.' }
$directory = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ((Test-Path -LiteralPath $directory) -or (Test-Path -LiteralPath $build)) { throw 'Use a fresh task.' }
$dotnet = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'
$flow = Join-Path $root 'builds\windows\20261230-face-portable-r20\DeskSources'
$pins = @{
    'Session.cs' = '2E919E1E1EDC579B480EE0DB80709C6358661B7AB1B7E83C5009657C1EC9FD66'
    'TemporalActions.cs' = 'A3C342D3C56185CEE174DBA2B8B18B20AB397DDEC2BC00EE4F629BC2356EC6DD'
    'Continuity.cs' = '038276BA722A7833DC9E2280D0115FD701E8A121BED33DC29261EA15E49CCCF6'
    'BlinkGuard.cs' = '784FD1E505D8ECB824C158F41D0A32E285CBBF3929A90E32FE5A135E0FD38AF0'
}
foreach ($name in $pins.Keys) {
    if ((Get-FileHash -LiteralPath (Join-Path $flow $name)).Hash -cne $pins[$name]) { throw "Changed r20 $name" }
}
$null = & (Join-Path $PSScriptRoot 'Invoke-Development.ps1') -Action NewTask -Task $Task
$evidence = Join-Path $directory 'evidence'
$project = Join-Path $script:RightpadSourceRoot 'windows\Rightpad.Face.SafetyCheck\Rightpad.Face.SafetyCheck.csproj'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_ROOT = Split-Path $dotnet -Parent
$env:DOTNET_CLI_HOME = New-RightpadDirectory (Join-Path $build 'cli')
$env:TEMP = New-RightpadDirectory (Join-Path $build 'tmp')
$env:TMP = $env:TEMP
$offline = New-RightpadDirectory (Join-Path $build 'offline')
$env:DOTNET_PROCESSOR_COUNT = '2'
$env:NUGET_PACKAGES = New-RightpadDirectory (Join-Path $build 'packages')
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$previous = Join-Path $root 'test-results\20261230-face-output-r8\manifest.json'
if ((Get-FileHash -LiteralPath $previous).Hash -cne '44FE68B1B7C55EDE379E2012CAA4F49891DB3C88AB5401872949E3D86E24DD22') { throw 'Wrong simulation baseline' }
$sources = Join-Path $RightpadSourceRoot 'windows\Rightpad.Face.OutputCheck'
$baseline = @(Get-Content -LiteralPath $previous -Raw -Encoding utf8 | ConvertFrom-Json | Where-Object {
    $_.path.StartsWith("$sources\") -or $_.path.EndsWith('\OutputSession.cs')
})
foreach($item in $baseline) {
    if((Get-FileHash -LiteralPath $item.path).Hash -cne $item.sha256) {throw "Changed input $($item.path)"}
}
if(@(Get-ChildItem -LiteralPath $sources -File | Where-Object FullName -notin $baseline.path).Count){throw 'Unpinned extra file'}
# Keep the original r8 and r22 kits untouched. Add partial hooks only to the
# candidate copy. A missing or repeated anchor fails before compilation.
$shared = New-RightpadDirectory (Join-Path $build 'SafetySources')
function Write-SafetyAdapter([string]$Name,[System.Collections.IDictionary]$Hooks) {
    $data=[IO.File]::ReadAllText("$sources\$Name.cs")
    foreach($anchor in $Hooks.Keys) {
        if([regex]::Matches($data,[regex]::Escape($anchor)).Count -ne 1){throw "Adapter $Name $anchor"}
        $data=$data.Replace($anchor,$Hooks[$anchor])
    }
    [IO.File]::WriteAllText("$shared\$Name.cs",$data)
}
Write-SafetyAdapter 'FaceEndpoint' ([ordered]@{
    'sealed class FaceEndpoint :'='sealed partial class FaceEndpoint :'
    'desk.Acquire();'='desk.AcquireFor(connection);'
    'new DeadlineWake(_ => Tick())'='new DeadlineWake(_ => Wake())'
    'return !retiring && state =='='return Permitted(now) && state =='
    'catch { return Stop(LinkState.OutputUnknown, padDirty); }'='catch (RevokedBeforeWrite) { return Stop(LinkState.Rejected, padDirty); } catch { return Stop(LinkState.OutputUnknown, padDirty); }'
    'catch { Stop(LinkState.OutputUnknown, padDirty); }'='catch (RevokedBeforeWrite) { Stop(LinkState.Rejected, padDirty); } catch { Stop(LinkState.OutputUnknown, padDirty); }'
})
Write-SafetyAdapter 'SimulatedDesk' ([ordered]@{
    'sealed class SimulatedDesk :'='sealed partial class SimulatedDesk :'
    'SimulatedDesk(RuntimeSettings? initial = null)'='SimulatedDesk(RuntimeSettings? initial = null, Func<long>? phoneClock = null, Action<System.Net.IPAddress,byte[]>? reply = null)'
    '(_,_) => throw new InvalidOperationException("No phone traffic"), keyboardFactory:'='reply ?? ((_,_) => throw new InvalidOperationException("No phone traffic")), clock:phoneClock, keyboardFactory:'
    'if (guard != null && !guard())'='BeforeGate?.Invoke(source); if (guard != null && !guard())'
    'padState = pad.Update(source, state, axis);'='var merged = MergeCurrent(source, state, axis); BeforeSubmission(); padState = merged; PadHistory.Add(padState); AfterPadWrite?.Invoke(source);'
    'if (down) keyboard.Add(key);'='BeforeSubmission(); if (down) keyboard.Add(key);'
    'if (down) mouse.Add(button);'='BeforeSubmission(); if (down) mouse.Add(button);'
    'Dx += dx; Dy += dy;'='Dx += dx; Dy += dy; AfterMove?.Invoke(dx,dy);'
    'owner.SetKey(key, down);'='WriteKey(key, down); private void WriteKey(ModeKey k,bool d) { owner.SetKey(k,d); owner.AfterEdge?.Invoke(k.Id,d); }'
    'public void SetButton(ModeMouseButton button, bool down)'='public void SetButton(ModeMouseButton button, bool down) { WriteButton(button,down); AfterEdge?.Invoke(button.ToString(),down); } private void WriteButton(ModeMouseButton button,bool down)'
})
& $dotnet build $project -c Release -m:1 -nr:false -p:UseSharedCompilation=false --disable-build-servers --source $offline "-p:RightpadArtifactScope=$Task" '-p:RightpadFaceSimulation=true' '-p:NuGetAudit=false' '-p:EnableSourceControlManagerQueries=false' 2>&1 |
    Tee-Object -FilePath (Join-Path $evidence 'build.log')
if ($LASTEXITCODE) { throw 'Isolated build failed.' }
$out = Join-Path $build 'Rightpad.Face.SafetyCheck\bin\Release\net10.0-windows'
if (Get-ChildItem -LiteralPath $out -Recurse -File | Where-Object Name -Match 'VirtualHid|Receiver.exe|Recovery.exe|onnx|Camera') {
    throw 'Unexpected payload in offline fixture.'
}
$runtime = Join-Path (Split-Path $project -Parent) 'Runtime'
$java = 'C:\Program Files\Android\Android Studio\jbr\bin'
$capture = Join-Path $RightpadSourceRoot 'android\app\src\main\java\com\rightpad\capture'
$jvm = New-RightpadDirectory (Join-Path $build 'phone')
$senderSources = @('ControlRect','ModeFixedRegions','ModeContactStream','GamepadSendState','GamepadState',
    'GamepadStateSubmission','GamepadProtocol','TouchSample','ProtocolV2Encoder') |
    ForEach-Object { Join-Path $capture "$_.java" }
# Retain the edge queue, contact counters, refresh logic and packet encoder.
# Exclude Android logging, socket creation and the worker in the generated copy.
$leftSource = Join-Path $capture 'LeftHandSender.java'
$left = [IO.File]::ReadAllText($leftSource)
$left = $left.Substring(0,$left.IndexOf('    private void sendLoop()', [StringComparison]::Ordinal))
$left = $left.Replace('import android.util.Log;', '').Replace('import java.security.SecureRandom;', '')
$left = $left.Replace('private final SecureRandom routeIds = new SecureRandom();', '')
$left = $left.Replace('routeIds.nextLong()', '7L')
$left = $left.Replace('worker = new Thread(this::sendLoop, "RightpadLeftSender");','worker = null;')
$left = $left.Replace('worker.start();','')
if ($left -match 'new Thread|worker\.start|new Datagram|sendLoop|SecureRandom') { throw 'Unexpected left transport.' }
$left += '    byte[] read() throws InterruptedException { refreshAt=0; return nextPacket().bytes(); }
    public void close() {}
}'
$leftFixture = Join-Path $jvm 'LeftHandSender.java'
[IO.File]::WriteAllText($leftFixture,$left)
& "$java\javac.exe" -J-XX:ActiveProcessorCount=2 -proc:none -encoding UTF-8 -classpath $jvm -d $jvm @senderSources $leftFixture "$runtime\PhoneFrames.java" 2>&1 |
    Tee-Object -FilePath (Join-Path $evidence 'phone-build.log')
if ($LASTEXITCODE) { throw 'Phone fixture build failed.' }
if ($BuildOnly) { return }
& "$java\java.exe" -XX:ActiveProcessorCount=2 -cp $jvm com.rightpad.capture.PhoneFrames |
    Set-Content -LiteralPath (Join-Path $evidence 'phone-frames.txt') -Encoding ascii
if ($LASTEXITCODE) { throw 'Android sender check failed.' }
& (Join-Path $out 'Rightpad.Face.SafetyCheck.exe') --check $evidence 2>&1 |
    Tee-Object -FilePath (Join-Path $evidence 'check.log')
if ($LASTEXITCODE) { throw 'Isolated checks failed.' }
$items = @(
    Get-ChildItem -LiteralPath $out -File
    Get-ChildItem -LiteralPath $evidence -File
    Get-ChildItem -LiteralPath $shared -File
    Get-Item -LiteralPath $baseline.path
    Get-Item -LiteralPath $previous
    Get-Item -LiteralPath @($pins.Keys | ForEach-Object {Join-Path $flow $_})
    Get-ChildItem -LiteralPath "$RightpadSourceRoot\windows\Rightpad.Receiver" -Recurse -File |
        Where-Object {$_.Extension -in '.cs','.xaml','.csproj' -and $_.FullName -notmatch '\\(bin|obj)\\'}
    Get-Item -LiteralPath $PSCommandPath
    Get-Item -LiteralPath (Join-Path $PSScriptRoot 'Test-FaceDesktop.ps1')
    Get-ChildItem -LiteralPath (Split-Path $project -Parent) -File
    Get-ChildItem -LiteralPath (Join-Path (Split-Path $project -Parent) 'Protection') -File
    Get-ChildItem -LiteralPath (Join-Path (Split-Path $project -Parent) 'Recovery') -File
    Get-ChildItem -LiteralPath $runtime -File
    Get-Item -LiteralPath $senderSources
    Get-Item -LiteralPath $leftSource,$leftFixture
)
$items | Sort-Object FullName | ForEach-Object {
    [ordered]@{path=$_.FullName; bytes=$_.Length; sha256=(Get-FileHash -LiteralPath $_.FullName).Hash}
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $directory 'manifest.json') -Encoding UTF8
