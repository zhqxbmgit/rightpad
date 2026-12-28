namespace Rightpad.Face.NightStudy;

internal readonly record struct Summary(string Headline,string Exposure,string Eyes,string Signals);

// Report observations, never select a mode, infer why automatic exposure
// changed, or treat more measurements as a better action classifier.
internal static class Analysis
{
    internal static bool Enough(StageResult s)=>Limits.Enough(s.Limit.Paired,s.Rate);

    private static string Names(IEnumerable<StageResult> stages)=>
        string.Join("、",stages.Select(s=>s.Fps))+" 帧档";

    internal static string Side(int direction)=>direction switch
    {
        -1=>"左眼",1=>"右眼",_=>"无固定暗侧"
    };
    private static string Exposure(StageResult[] all)
    {
        var missing=all.Where(s=>!Enough(s)).ToArray();
        var over=all.Where(s=>s.Limit.OverPeriod>0).ToArray();
        if(missing.Length>0) return Names(missing)+"同帧读数不足。"+
            (over.Length>0?Names(over)+"有曝光超过帧周期。":"控件读数不能填补缺失。");
        if(over.Length>0) return Names(over)+"有曝光超过帧周期，需核对实际送达节奏。";
        if(all.Any(s=>s.Limit.Mode!=all[0].Limit.Mode || s.Limit.Mode is not ("自动" or "手动")))
            return "三档曝光模式不一致或不明，无法单独判断帧率影响。";
        var high=all.Where(s=>s.Limit.BothHigh*2>s.Rate.FreshFrames).ToArray();
        if(high.Length>0) return Names(high)+"中，超过一半的有效帧同时满足曝光接近帧周期和 ISO ≥ 6400。";
        var near=all.Where(s=>s.Limit.NearPeriod*2>s.Rate.FreshFrames).ToArray();
        if(near.Length>0) return Names(near)+"中，超过一半的有效帧曝光接近帧周期。";
        var unknown=all.Where(s=>(s.Limit.NearPeriod+s.Rate.FreshFrames-s.Exposure.TimeMs.Count)*2>s.Rate.FreshFrames).ToArray();
        return unknown.Length>0?Names(unknown)+"曝光时间有缺失，无法确认接近帧周期的读数是否过半。":
            "三档中，接近帧周期的曝光读数都没有超过有效帧的一半。";
    }

    private static string Signals(StageResult[] all)
    {
        if(all.Any(s=>!s.Eyes.Comparable)) return "仅展示有效档位。定位覆盖不足的档位不参与比较。";
        var more=all.Where(s=>s.Methods.C.Both>s.Methods.Original.Both).ToArray();
        var fewer=all.Where(s=>s.Methods.C.Both<s.Methods.Original.Both).ToArray();
        string relation=(more.Length>0,fewer.Length>0) switch
        {
            (true,true)=>"原方法与 C 各有双眼可测次数较多的档位。",
            (true,false)=>Names(more)+"中，C 比原方法多测到双眼。",
            (false,true)=>Names(fewer)+"中，原方法比 C 多测到双眼。",
            _=>"三档中原方法与 C 双眼可测次数相同。"
        };
#if NIGHT_WATCH
        return relation+"可测次数不代表动作识别准确率。";
#else
        int above=all.Count(s=>s.Methods.F.Both>s.Methods.C.Both);
        int below=all.Count(s=>s.Methods.F.Both<s.Methods.C.Both);
        return relation+((above,below) switch
        {
            (0,0)=>"F 和 C 在各档的次数相同。",
            (_,0)=>$"F 在 {above} 个档位比 C 多。",
            (0,_)=>$"F 在 {below} 个档位比 C 少。",
            _=>"F 与 C 的差异随档位变化。"
        });
#endif
    }

    internal static Summary Explain(Results results)
    {
        StageResult[] all=[results.Fast,results.Middle,results.Slow];
        string exposure=Exposure(all),signals=Signals(all);
        Summary Say(string title,string eyes)=>new(title,exposure,eyes,signals);
        var missing=all.Where(r=>!r.Eyes.Comparable).ToArray();
        if(missing.Length>0) return Say("数据不足，暂不比较三档眼区",missing.Length==1?
            $"{Names(missing)}有 {missing[0].Eyes.Count} 对有效位置，覆盖 {missing[0].Eyes.Coverage:F1}%。需要至少 20 对且覆盖达到 70%。":
            Names(missing)+"的有效双眼位置不足 20 对或覆盖低于 70%。");
        if(all.Any(s=>s.Eyes.Direction!=all[0].Eyes.Direction || s.Eyes.Direction==0))
            return Say("三档未出现一致的暗侧","请分别看两侧亮度和对比度，不能把不同眼睛当作同一侧比较。");
        int side=all[0].Eyes.Direction;
        string dark=Side(side);
        var eyes=all.Select(r=>(side<0?r.Eyes.Left:r.Eyes.Right)!.Value).ToArray();
        // Match the precision of displayed medians. Do not describe a change
        // that is invisible at this precision or claim a meaningful effect.
        double Compare(double? x)=>Math.Round(x!.Value,1);
        bool contrastLoss=Compare(eyes[2].Contrast)<Compare(eyes[0].Contrast);
        bool brighter=Compare(eyes[2].Light.Median)>Compare(eyes[0].Light.Median);
        string contrast=contrastLoss?"降低":Compare(eyes[2].Contrast)>Compare(eyes[0].Contrast)?"升高":"相近";
        string line=$"按 60、50、30 帧档，{dark}亮度依次为 {eyes[0].Light.Median:F1}、{eyes[1].Light.Median:F1}、{eyes[2].Light.Median:F1}。30 档较 60 档对比度{contrast}。";
        var gaps=all.Where(s=>s.Rate.Delivery.Gaps>0 || s.Rate.Source.Gaps>0 || s.Rate.MissingSource+s.Rate.RepeatedSource>0).ToArray();
        if(brighter && contrastLoss)
        {
            if(gaps.Length>0) line=$"{dark}对比度从 60 档的 {eyes[0].Contrast:F1} 降至 30 档的 {eyes[2].Contrast:F1}。{Names(gaps)}另有时序异常。";
            return Say($"30 帧档的{dark}更亮，但对比度低于 60 帧档",line);
        }
        if(gaps.Length>0)
            return Say($"三档均为{dark}偏暗，部分画面时序异常",line);
        if(all.Any(s=>!Enough(s))) return Say($"三档均为{dark}偏暗，曝光信息不全",line);
        return Say($"三个档位均为{dark}偏暗",line);
    }
}
