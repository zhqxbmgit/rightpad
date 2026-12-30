# Preserve all inputs (including the 13.7 launcher's byte-level checks).
# Called by Test-FaceTimedDesk only, after checking the r20 input manifest.
function Write-TimedDeskSources([string]$Target, [hashtable]$Originals, [hashtable]$Hashes) {
    function Write-DeskUnit([string]$Name, [Collections.IDictionary]$Changes) {
        $source=$Originals[$Name]
        if((Get-FileHash -LiteralPath $source).Hash -cne $Hashes[$source]){throw "Source mismatch $Name"}
        $body=[IO.File]::ReadAllText($source).Replace("`r`n","`n")
        foreach($old in $Changes.Keys) {
            $find=$old.Replace("`r`n","`n")
            $at=$body.IndexOf($find,[StringComparison]::Ordinal)
            if($at -lt 0 -or $at -ne $body.LastIndexOf($find,[StringComparison]::Ordinal)){
                throw "Expected one insertion point: $Name $old"
            }
            $body=$body.Replace($find,$Changes[$old].Replace("`r`n","`n"))
        }
        $dest=Join-Path $Target $Name
        if(Test-Path -LiteralPath $dest){throw 'Fresh output required'}
        [IO.File]::WriteAllText($dest,$body)
    }

    Write-DeskUnit 'Program.cs' ([ordered]@{
        '(!supervised && args.Length != 0)'='!supervised'
    })
    Write-DeskUnit 'DeskLifetime.cs' ([ordered]@{
        'TrialUs = 300_000_000;'=@'
TrialUs = 120_000_000;
    internal const int TrialMs = (int)(TrialUs/1000);
    // The supervisor requests a clean stop before this independent
    // child-only watchdog can expire. Neither depends on a UI tick.
    internal static Timer CameraCutoff(Action close) =>
        new Timer(_ => close(), null, TrialMs, Timeout.Infinite);
'@
        'supervised ? 360 : 0'='supervised ? TrialMs/1000 : 0'
        'elapsed < seconds + 5.0'='elapsed < seconds'
    })
    Write-DeskUnit 'Capture.cs' ([ordered]@{
        'TailCaptureLimit=360'='TailCaptureLimit=DeskLifetime.TrialMs/1000'
    })
    Write-DeskUnit 'TinyVideo.cs' ([ordered]@{
        '        using (var capture = new MediaCapture())'=@'
        using (var cutoff = DeskLifetime.CameraCutoff(() => Environment.Exit(72)))
        using (var capture = new MediaCapture())
'@
    })
    Write-DeskUnit 'Recognition.cs' ([ordered]@{
        '    private long first, pulse;'=@'
    private long first, pulse, captureStart;
    internal long CaptureStart => Interlocked.Read(ref captureStart);
#if DESK_CHECK
    private System.Threading.Timer? checkTimer;
    internal void ExpireSoon() => checkTimer!.Change(80,Timeout.Infinite);
#endif
'@
        'DeskLifetime.TrialEnded(supervised,start,now)'='DeskLifetime.TrialEnded(supervised,CaptureStart,now)'
        '                using var source = CancellationTokenSource.CreateLinkedTokenSource(token);'=@'
                using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
                Interlocked.Exchange(ref captureStart,Time.Now);
                // Include device setup, preparation, background and pauses.
                // Close cancels the linked pump, releases actions and joins both children.
                using var limit = new System.Threading.Timer(_ => Close(), null,
                    supervised ? DeskLifetime.TrialMs-250 : Timeout.Infinite, Timeout.Infinite);
#if DESK_CHECK
                if(supervised) checkTimer=limit;
#endif
'@
    })
    Write-DeskUnit 'Panel.Desk.cs' ([ordered]@{
        '陪同体验最长 5 分钟'='取景满 2 分钟自动停止'
        'DeskLifetime.TrialEnded(supervised,source.First,clock())'='DeskLifetime.TrialEnded(supervised,source.CaptureStart,clock())'
        'source.First + Recognition.Limit'='source.CaptureStart + Recognition.Limit'
    })
    Write-DeskUnit 'ContinuousChecks.cs' ([ordered]@{
        'start+299999999'='start+119999999'
        'start+300000000'='start+120000000'
        '!DeskLifetime.WithinCapture(DeskLifetime.CaptureSeconds(true),360,360) &&'=@'
DeskLifetime.CaptureSeconds(true)==120 && DeskLifetime.TrialMs==120000 &&
               DeskLifetime.WithinCapture(120,119.999,119.999) &&
               !DeskLifetime.WithinCapture(120,0,120) &&
'@
        'DeskLifetime.CaptureSeconds(true),365,0'='DeskLifetime.CaptureSeconds(true),120,0'
        'supervised 300s/360s limits'='supervised 120s incl preparation'
    })
    Write-DeskUnit 'Checks.cs' ([ordered]@{
        ("        More(20);`n        Click(`"share`");`n        WaitFor(()=>stage==Stage.Done,`"Clean close`");")=@'
        More(20);
        Deactivate();
        run.ExpireSoon();
        WaitFor(()=>stage==Stage.Done,"Independent deadline");
        Expect(run.Done && run.CaptureStart>0 && run.CaptureStart<=run.First && !disposed &&
            !share && result!=null && !session.Read().Any && buttons.ContainsKey("share"),
            "Wait for explicit handback after timer");
        Snapshot("12-timed",780,510);
        Console.WriteLine("PASS TIMED background source expiry without display offset, release before explicit share");
        Click("share");
'@
    })
}
