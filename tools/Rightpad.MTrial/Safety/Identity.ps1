function HashOf([string]$path) {(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
function Save($name,$value){
 $dest=Join-Path $root $name
 $temp=Join-Path $root ('guard-'+[guid]::NewGuid().ToString('N')+'.tmp')
 $value | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $temp -Encoding UTF8
 if(Test-Path -LiteralPath $dest){[IO.File]::Replace($temp,$dest,($temp+'.previous'))}else{[IO.File]::Move($temp,$dest)}
}
function Get-DesktopIdentity($process) {
    if (!('RightpadDevToken' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
public static class RightpadDevToken {
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t);
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool GetTokenInformation(IntPtr t, int c, IntPtr b, int n, out int needed);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool QueryInformationJobObject(IntPtr j, int c, IntPtr b, int n, out int needed);
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint id);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool GetUserObjectInformation(IntPtr h, int i, StringBuilder b, int n, out int needed);
    public static string Integrity(IntPtr process) {
        IntPtr token;
        if (!OpenProcessToken(process, 8, out token)) throw new Win32Exception();
        try {
            int n; GetTokenInformation(token, 25, IntPtr.Zero, 0, out n);
            IntPtr b = Marshal.AllocHGlobal(n);
            try {
                if (!GetTokenInformation(token, 25, b, n, out n)) throw new Win32Exception();
                return new SecurityIdentifier(Marshal.ReadIntPtr(b)).Value;
            } finally { Marshal.FreeHGlobal(b); }
        } finally { CloseHandle(token); }
    }
    public static string Desktop(uint thread) {
        int n; var b = new StringBuilder(512);
        if (!GetUserObjectInformation(GetThreadDesktop(thread), 2, b, 1024, out n)) throw new Win32Exception();
        return b.ToString();
    }
    public static int CurrentJobFlags() {
        int n; int size = IntPtr.Size == 8 ? 144 : 112;
        IntPtr b = Marshal.AllocHGlobal(size);
        try {
            if (!QueryInformationJobObject(IntPtr.Zero, 9, b, size, out n)) throw new Win32Exception();
            return Marshal.ReadInt32(b, 16);
        } finally { Marshal.FreeHGlobal(b); }
    }
}
'@
    }
    $cim = Get-CimInstance Win32_Process -Filter "ProcessId=$($process.Id)"
    $owner = Invoke-CimMethod -InputObject $cim -MethodName GetOwner
    if ($owner.ReturnValue -ne 0) { throw 'Cannot verify process owner.' }
    $explorers = @(Get-CimInstance Win32_Process -Filter "Name='explorer.exe'" | Where-Object {
        $o = Invoke-CimMethod -InputObject $_ -MethodName GetOwner
        $o.ReturnValue -eq 0 -and "$($o.Domain)\$($o.User)" -eq $plan.user
    })
    [pscustomobject]@{
        User = "$($owner.Domain)\$($owner.User)"
        SessionId = $process.SessionId
        ExplorerSessionIds = @($explorers | ForEach-Object SessionId | Select-Object -Unique)
        IntegritySid = [RightpadDevToken]::Integrity($process.Handle)
        Desktop = [RightpadDevToken]::Desktop($process.Threads[0].Id)
        ParentPid = $cim.ParentProcessId
    }
}
function Get-OwnContext {
    $self = Get-Process -Id $PID
    $context = Get-DesktopIdentity $self
    $cim = Get-CimInstance Win32_Process -Filter "ProcessId=$PID"
    $scheduler = Get-CimInstance Win32_Service -Filter "Name='Schedule'"
    $result = [ordered]@{
        pid = $PID
        createdUtc = $self.StartTime.ToUniversalTime().ToString('o')
        parent = [int]$cim.ParentProcessId
        scheduler = [int]$scheduler.ProcessId
        user = $context.User
        session = $context.SessionId
        explorerSessions = @($context.ExplorerSessionIds)
        integrity = $context.IntegritySid
        desktop = $context.Desktop
        jobFlags = [RightpadDevToken]::CurrentJobFlags()
        at = (Get-Date).ToUniversalTime().ToString('o')
    }
    if ($result.parent -ne $result.scheduler) {
        throw "Guard parent is not the Task Scheduler service (parent=$($result.parent) scheduler=$($result.scheduler))."
    }
    if ($result.user -ne $plan.user -or $result.session -ne $plan.session -or
        $result.integrity -ne $plan.integritySid -or $result.desktop -ne $plan.desktop) {
        throw "Guard context mismatch: user=$($result.user) session=$($result.session) integrity=$($result.integrity) desktop=$($result.desktop)."
    }
    if ($result.jobFlags -band 0x2000) { throw 'Guard inherited KILL_ON_JOB_CLOSE.' }
    $result
}
function Receiver {
 $p=@(Get-Process -Name 'Rightpad.Receiver' -ErrorAction SilentlyContinue | Where-Object SessionId -eq $plan.session)
 if($p.Count -gt 1){throw 'Multiple interactive Receivers'}
 if($p.Count -eq 1){$p[0]}
}
function Health($p,[bool]$connected) {
 if(!$p){return}
 $ports=@(Get-NetUDPEndpoint -LocalPort 50000,50001 -ErrorAction SilentlyContinue)
 if($ports.Count -ne 2 -or @($ports | Where-Object OwningProcess -ne $p.Id).Count){return}
 $flight=if($p.Path -eq $plan.testExe){$plan.trialFlight}else{$plan.flight}
 if(!(Test-Path -LiteralPath $flight)){return}
 $s=FastTail $flight 30 | ForEach-Object {try{$_|ConvertFrom-Json}catch{}} | Where-Object { $_.receiverPid -eq $p.Id -and $_.type -eq 'snapshot' } | Select-Object -Last 1
 if($s -and $s.runtimeState -eq 'Running' -and $s.mouseBackend -eq 'libvirtualhid' -and $s.gamepadAvailable -and !$s.lastError -and
    $s.mouseOutputFailures -eq 0 -and (!$connected -or $s.connectionState -eq 'Connected') -and
    [Math]::Abs(([datetimeoffset]::Now-[datetimeoffset]::Parse($s.wallTime)).TotalSeconds) -lt 5){return $s}
}
function AssertPackage([string]$directory,$entries) {
    $resolved=Get-Item -LiteralPath $directory -Force
    if($resolved.FullName -ne [IO.Path]::GetFullPath($directory) -or ($resolved.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Unexpected package path: $directory"}
    $files=@(Get-ChildItem -LiteralPath $directory -Force)
    if($files.Count -ne @($entries).Count -or @($files|Where-Object PSIsContainer).Count){throw "Unexpected package file set in $directory"}
    foreach($entry in $entries){
        if([IO.Path]::GetFileName($entry.name) -ne $entry.name -or
           (HashOf (Join-Path $directory $entry.name)) -ne $entry.hash){throw "Package hash mismatch in $directory"}
    }
}
function AssertLoaded($proc,$expected){
  $proc.Refresh()
  $modules=@($proc.Modules | Where-Object ModuleName -eq 'Rightpad.Receiver.dll')
  if($modules.Count -ne 1 -or $modules[0].FileName -ne $plan.dll -or (HashOf $modules[0].FileName) -ne $expected){throw 'Unexpected loaded receiver DLL'}
  $bridge=@($proc.Modules | Where-Object ModuleName -eq 'Rightpad.VirtualHid.dll')
  if($bridge.Count -ne 1 -or $bridge[0].FileName -ne "$($plan.formal)\Rightpad.VirtualHid.dll"){throw 'Unexpected loaded HID bridge'}
}
function FastTail([string]$path,[int]$count) {
 $stream=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
 try{
  $offset=[math]::Max([long]0,($stream.Length-262144L))
  $stream.Position=$offset
  $read=[IO.StreamReader]::new($stream,[Text.Encoding]::UTF8)
  try{$read.ReadToEnd() -split '\r?\n' |Select-Object -Last $count}finally{$read.Dispose()}
 }finally{$stream.Dispose()}
}
function ArgsOf($p){(Get-CimInstance Win32_Process -Filter "ProcessId=$($p.Id)").CommandLine}
function AssertBare($p){
    $line=ArgsOf $p
    if(!$p -or $p.Path -ne $plan.exe -or !$line -or $line.Trim().Trim('"') -ne $plan.exe){throw 'Receiver is not using the ordinary daily launch with its default settings'}
}
function WaitProductWatcher($owner,[string]$hash) {
    $path=Join-Path $plan.formal 'Rightpad.Recovery.exe'
    $creation=$owner.StartTime.ToFileTimeUtc()
    $identity=' '+$owner.Id+' '+$creation+' '
    $until=[DateTime]::UtcNow.AddSeconds(9)
    do{
        $children=@(Get-CimInstance Win32_Process -Filter "Name='Rightpad.Recovery.exe' AND ParentProcessId=$($owner.Id)")
        if($children.Count -eq 1 -and $children[0].ExecutablePath -eq $path -and $children[0].SessionId -eq $plan.session -and $children[0].CommandLine.Contains($identity)){
            $event=$null
            if([Threading.EventWaitHandle]::TryOpenExisting(('Local\rightpad.Receiver.PlannedExit.'+$owner.Id+'.'+$creation),[ref]$event)){
                $wasDisarmed=$event.WaitOne(0)
                $event.Dispose()
                $w=Get-Process -Id $children[0].ProcessId -ErrorAction Stop
                $null=$w.Handle
                if(!$wasDisarmed -and $w.Path -eq $path -and !$w.HasExited -and (HashOf $path) -eq $hash){return $w}
            }
        }
        Start-Sleep -Milliseconds 150
    }while([DateTime]::UtcNow -lt $until -and !$owner.HasExited)
    throw 'Could not verify the armed daily watcher'
}
