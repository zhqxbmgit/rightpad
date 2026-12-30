# Assemble a private revision of the paired training transport and worker.
# Both inputs are pinned by Test-FaceAugment. Do not modify the shared r4 files.
function New-AugmentTransport([string]$Repository,[string]$Destination) {
    function Replace-AugmentAnchor([string]$Body,[string]$Old,[string]$New) {
        if ($Body.IndexOf($Old,[StringComparison]::Ordinal) -lt 0 -or
            $Body.IndexOf($Old,[StringComparison]::Ordinal) -ne $Body.LastIndexOf($Old,[StringComparison]::Ordinal)){
            throw "Unexpected original training source"
        }
        return $Body.Replace($Old,$New)
    }
    $hostSource=[IO.File]::ReadAllText("$Repository\windows\Rightpad.Face.TcnLibrary\Teach.cs")
    $hostSource=Replace-AugmentAnchor $hostSource '"TSEQ"u8' '"A102"u8'
    $hostSource=Replace-AugmentAnchor $hostSource 'await pipe.WriteAsync(data,stop);' 'await pipe.WriteAsync(data,stop);
                    MemoryMarshal.AsBytes(row.Gray.Span).CopyTo(data);
                    await pipe.WriteAsync(data,stop);'
    [IO.File]::WriteAllText("$Destination\Teach.cs",$hostSource)

    $py=[IO.File]::ReadAllText("$Repository\tools\Rightpad.Face.TcnTrial\teach.py")
    $py=Replace-AugmentAnchor $py 'b"TSEQ" and 0 <= n <= 16' 'b"A102" and n == 16'
    $py=Replace-AugmentAnchor $py 'global model, alignment, selection' 'global model, alignment, selection, enhance'
    $py=Replace-AugmentAnchor $py '    import model' '    import enhance
    require(Path(enhance.__file__).resolve().parent == HERE)
    import model'
    $py=Replace-AugmentAnchor $py 'def image():' 'def image(gray=False):'
    $py=Replace-AugmentAnchor $py 'np.abs(a).max() <= 3' '((a.min()>=0 and a.max()<=255) if gray else np.abs(a).max()<=3)'
    $py=Replace-AugmentAnchor $py '    names = alignment.ORDER' '    raw_groups = []
    names = alignment.ORDER'
    $py=Replace-AugmentAnchor $py '        ticks = []' '        raw_clip = torch.empty_like(clip)
        raw_groups.append(raw_clip)
        ticks = []'
    $py=Replace-AugmentAnchor $py 'clip[k].copy_(image())' 'clip[k].copy_(image())
            raw_clip[k].copy_(image(True))'
    $py=Replace-AugmentAnchor $py 'for x in groups+times:' 'for x in groups+times+raw_groups:'
    $py=Replace-AugmentAnchor $py 'model.fit(images,labels,delta,device,small=True,controls=controls)' 'enhance.fit(model,images,pad([raw_groups[i] for i in ids],batch_first=True),labels,delta,device,controls)'
    [IO.File]::WriteAllText("$Destination\teach.py",$py)
}
