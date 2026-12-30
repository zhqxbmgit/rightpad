# Prepare a new supervised candidate without changing the r20/r21 kits.
function Write-JointSources([string]$Flow,[string]$Target,[string]$Repo){
    foreach($unit in Get-ChildItem -LiteralPath $Flow -File -Filter '*.cs'){
        [IO.File]::Copy($unit.FullName,"$Target\$($unit.Name)",$false)
    }
    foreach($leaf in 'Panel.Editor.cs','Panel.Layout.cs'){
        [IO.File]::Copy("$Repo\windows\Rightpad.Face.EyeActions\$leaf","$Target\$leaf",$false)
    }
    [IO.File]::Copy("$Repo\windows\Rightpad.Face.OutputCheck\SimulatedDesk.cs","$Target\SimulatedDesk.cs",$false)
    function Set-JointPart([string]$Name,[string]$Match,[string]$Replacement,[int]$Expected=1){
        $file="$Target\$Name.cs"
        $text=[IO.File]::ReadAllText($file).Replace([string][char]13,'')
        if([regex]::Matches($text,[regex]::Escape($Match)).Count -ne $Expected){throw "Wrong count in $Name $Match"}
        [IO.File]::WriteAllText($file,$text.Replace($Match,$Replacement))
    }
    Set-JointPart 'Session' 'ObserveTiming();' 'ObserveTiming(); ExportOwners();' 3
    # Share the exact receipt enum without linking the receiver into the face process.
    $state=@(Get-Content -LiteralPath "$Repo\windows\Rightpad.Face.OutputCheck\FaceEndpoint.cs" | Where-Object { $_ -cmatch '^internal enum LinkState ' })
    if($state.Count -ne 1){throw 'Expected the receipt state declaration'}
    [IO.File]::WriteAllText("$Target\LinkState.cs","namespace Rightpad.Face.Output; "+$state[0])
    Set-JointPart 'Program' '                return Panel.Check(args[0]);' '                using var pair = new LinkedPanel(); return Panel.Check(args[0]);'
    Set-JointPart 'Program' 'var app = new Application' 'using var pair = new LinkedPanel(); var app = new Application'
    Set-JointPart 'Panel.Desk' 'ReadSettings(); BuildPanel();' 'ReadSettings(); LinkedPanel.Current!.Attach(session,settings); BuildPanel();'
    Set-JointPart 'Panel.Desk' 'private bool CanEdit =>' @'
#if DESK_LIVE
    private bool AllowChanges => false;
#else
    private bool AllowChanges => CanEdit;
#endif
    private bool CanEdit =>
'@
    Set-JointPart 'Panel.Editor' 'CanEdit' 'AllowChanges' 2
    Set-JointPart 'Panel.Layout' 'bool edit=CanEdit' 'bool edit=AllowChanges'
    Set-JointPart 'Panel.Desk' 'settings.Save(v.Plan);' @'
#if DESK_CHECK
            settings.Save(v.Plan);
#else
            throw new InvalidOperationException("Read only");
#endif
'@
    Set-JointPart 'Panel.Desk' 'throw new InvalidOperationException("Read only");' 'if (!AllowChanges) throw new InvalidOperationException("Read only");'
    Set-JointPart 'Panel.Desk' 'rightpad · 轻闭方案 B · 单人定位 · 仅模拟' 'rightpad · 面部联合体验 · 轻闭方案 B · 仅模拟'
    Set-JointPart 'Panel.Desk' '点「开始识别」才打开摄像头。请单独使用。' '候选接收器已连接。请单独使用，点「开始识别」后取景两分钟。'
    Set-JointPart 'Panel.Desk' 'settings.HasFile ? "设置已保存" : "默认设置"' 'settings.HasFile ? "已同步 · 只读" : "默认设置"'
    Set-JointPart 'Panel.Desk' '        var back = Btn("back","返回设置",Back,marked:result == null || Dirty);' @'
#if DESK_LIVE
        if(result != null && !Dirty) Row(Btn("share","交给助手并关闭",HandBack,marked:true),line+4);
        else Row(Btn("close","关闭本轮",Exit,marked:true),line+4);
#else
        var back = Btn("back","返回设置",Back,marked:result == null || Dirty);
'@
    Set-JointPart 'Panel.Desk' ' : back,line+4);' (' : back,line+4);'+[char]10+'#endif')
    Set-JointPart 'SimulatedDesk' 'sealed class SimulatedDesk :' 'sealed partial class SimulatedDesk :'
    Set-JointPart 'SimulatedDesk' 'padState = pad.Update(source, state, axis);' 'var before = padState; padState = pad.Update(source, state, axis); CountPad(before);'
}
