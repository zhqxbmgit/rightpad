# Sibling apphosts. The parent supplies each with the other live PID, creation
# time and two hashes from the already validated kit. Never pass user bindings.
function Invoke-FaceJointPair([string]$Folder,$Manifest,[switch]$Real,[switch]$WrongPeer) {
    if ($WrongPeer -and $Real) { throw 'Negative test is fixture-only' }
    $taskName=Split-Path $Folder -Leaf
    $deskKind=if($Real){'Local'}else{'Verify'}
    $facePath="$Folder\candidate\$deskKind\Rightpad.Face.JointDesk.exe"
    $receiverPath="$Folder\candidate\Receiver$deskKind\Rightpad.Face.JointReceiver.exe"
    $id=[guid]::NewGuid().ToString('N')
    $receipt="$Folder\scratch\release-$id.log"
    $verified=@{}
    foreach($file in $Manifest){$verified[$file.Path]=$file.Hash}
    function New-PairedApp([string]$Path,[string]$Mode) {
        $info=[Diagnostics.ProcessStartInfo]::new($Path)
        $info.WorkingDirectory=Split-Path $Path -Parent
        $info.UseShellExecute=$false
        $info.CreateNoWindow=$true
        $info.RedirectStandardInput=$info.RedirectStandardError=$info.RedirectStandardOutput=$true
        $info.StandardInputEncoding=[Text.UTF8Encoding]::new($false)
        $info.ArgumentList.Add($Mode)
        $info.Environment['RIGHTPAD_SINGLE_DESK']=$taskName
        $info.Environment['RIGHTPAD_JOINT_ID']=$id
        $info.Environment['CUDA_VISIBLE_DEVICES']='-1'
        $info.Environment['DOTNET_PROCESSOR_COUNT']='2'
        $info.Environment['TEMP']=$info.Environment['TMP']="$Folder\scratch"
        $info.Environment['DOTNET_ROOT']='C:\rightpad-artifacts\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
        [Diagnostics.Process]::Start($info)
    }
    function Get-PeerStamp($Process,[string]$Path){
        $dll=[IO.Path]::ChangeExtension($Path,'.dll')
        if(!$verified[$Path] -or !$verified[$dll]){throw 'Unpinned peer'}
        $created=$Process.StartTime.ToUniversalTime().Ticks
        if($WrongPeer){$created++}
        "$($Process.Id) $created $($verified[$Path]) $($verified[$dll])"
    }
    $r=$f=$null
    try {
        $r=New-PairedApp $receiverPath '--paired'
        $rOut=$r.StandardOutput.ReadToEndAsync()
        $rErr=$r.StandardError.ReadToEndAsync()
        $f=New-PairedApp $facePath $(if($Real){'--panel'}else{'--verify'})
        $fErr=$f.StandardError.ReadToEndAsync()
        $toReceiver=Get-PeerStamp $f $facePath
        $toFace=Get-PeerStamp $r $receiverPath
        $r.StandardInput.WriteLine($toReceiver)
        $f.StandardInput.WriteLine($toFace)
        $r.StandardInput.Close()
        $f.StandardInput.Close()
        if(!$Real){
            $fOut=$f.StandardOutput.ReadToEndAsync()
            if(!$f.WaitForExit(90000) -or !$r.WaitForExit(10000)){throw 'Verify timeout'}
            $combined=$fOut.Result+$fErr.Result+$rErr.Result+$rOut.Result
            $stage=if($WrongPeer){'identity-refusal'}else{'joined'}
            [IO.File]::WriteAllText("$Folder\evidence\$stage.log",$combined)
            if($WrongPeer){
                if($r.ExitCode -ne 65 -or $f.ExitCode -ne 67 -or $combined -notmatch 'Unexpected process identity' -or
                    $combined -match 'MODEL pid|READY source|SHARE'){throw "Unexpected identity result $($r.ExitCode) $($f.ExitCode) $combined"}
                Write-Output 'PASS mismatched creation time rejected at both ends before settings or inference'
                return
            }
            if($f.ExitCode -or $r.ExitCode -or $fErr.Result -or $rErr.Result -or
                $combined -notmatch 'PASS TIMED background' -or $combined -notmatch 'PASS single CPU' -or
                $combined -notmatch 'PASS RECHECK background' -or $combined -notmatch 'MODEL_EXIT pid=\d+ ack=True forced=False code=0'){
                throw "Joined verification failed $($f.ExitCode) $($r.ExitCode) $combined"
            }
            $fixture=$rOut.Result|ConvertFrom-Json
            if($fixture.Down -ne 2 -or $fixture.Up -ne 2 -or $fixture.Duplicates.Count -ne 2){throw 'Incomplete merged fixture'}
            Write-Output "PASS attached drawing session, two duplicates, $($fixture.Down) downs and $($fixture.Up) ups, $($fixture.Fences) release boundaries"
            return
        }
        $lines=[Collections.Generic.List[string]]::new()
        while($null -ne ($line=$f.StandardOutput.ReadLine())){
            $lines.Add($line)
            if($line -ceq 'READY desk'){ Write-Output "READY paired panel pid=$($f.Id) receiver=$($r.Id)" }
            if($line -cmatch '^READY source=TailUhd60 '){ Write-Output 'READY camera' }
            if($line -cmatch '^(MODEL_)?EXIT pid=[0-9]+ ack=(True|False) forced=(True|False) code=-?[0-9]+$'){
                Add-Content -LiteralPath $receipt -Value $line -Encoding utf8
                Write-Output $line
            }
        }
        $f.WaitForExit()
        if(!$r.WaitForExit(10000)){throw 'Receiver did not exit'}
        Add-Content -LiteralPath $receipt -Value "PANEL pid=$($f.Id) exited=$($f.HasExited) code=$($f.ExitCode)" -Encoding utf8
        Add-Content -LiteralPath $receipt -Value "OBSERVER pid=$($r.Id) exited=$($r.HasExited) code=$($r.ExitCode)" -Encoding utf8
        if($f.ExitCode -or $r.ExitCode -or $fErr.Result -or $rErr.Result){
            throw "Incomplete joint run $($f.ExitCode) $($r.ExitCode) $($fErr.Result) $($rErr.Result)"
        }
        $ret=Read-DeskReturn $lines.ToArray()
        if($ret.Share){
            $summary=$rOut.Result|ConvertFrom-Json
            if($summary.Down -ne $summary.Up -or $summary.Fences -lt 1){throw 'Receiver release missing'}
            $ret.Reports
            $ret.Flow
            Write-Output ('MEMORY '+($summary|ConvertTo-Json -Depth 6 -Compress))
            Write-Output 'SHARED'
        }
        Write-Output "CLOSED both $receipt"
    } finally {
        foreach($child in $f,$r){
            if(!$child){continue}
            if(!$child.HasExited -and !$Real){$child.Kill($true);$child.WaitForExit()}
            $child.Dispose()
        }
    }
}
