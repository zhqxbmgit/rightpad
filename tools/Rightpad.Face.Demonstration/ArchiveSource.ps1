# Four shared files have opt-in archive branches. Pin both the full input and
# the exact text compiled in the original r6/r105 role. This is limited to the
# four known files. It is not a general C# preprocessor.
function Get-ArchiveSharedSource([string]$Repo){
    $fixed=@{
        'TcnLibrary\Trial.cs'=@('E320462647F7C66197058F025E41DB0C72D2171B383ED81C180BCC8C419822EE','CBF18F02122862B4F4211B503D6A971B63715852B9F61A7F4E77829DBF7770A7')
        'TcnLibrary\FitWindow.xaml.cs'=@('7DA5D03E6CAE8ABE6321C7B71FD9D73A7ED13525EACD4DC84A3A7536CD88968E','EA31C9F5BAB4FB5757D6502269C96A0207A0D6EC6546E93548B6A71DBE95D41D')
        'TcnLive\Source.cs'=@('94B7501C26215DD038608198C2E061B02994D744671B560EBFE2AED78238E18B','E8B1116616A490CF05BFE57F345B62794A6878FD88DA18604D9FBFB29F43E8C5')
        'TcnLive\LessonWindow.xaml.cs'=@('F6B52BE6F921643379676341D304A5B51D4CF38BBDB08787A9E6911EB9F464E5','167FD2E0441624753722CBBEF20E8FDD2AD29C1EBA35F87D348AEAE2FEBC3899')
    }
    foreach($file in $fixed.Keys|Sort-Object){
        $path="$Repo\windows\Rightpad.Face.$file"
        $actual=(Get-FileHash -LiteralPath $path).Hash
        if($actual -cne $fixed[$file][0]){throw "Unexpected shared source $file"}
        $original=Get-RightpadOriginalSourceHash $path
        if($original -cne $fixed[$file][1]){throw "Legacy branch changed $file"}
        [pscustomobject]@{Path=$path;Full=$actual;Original=$original}
    }
}
function Get-RightpadOriginalSourceHash([string]$File){
    $text=[IO.File]::ReadAllText($File,[Text.UTF8Encoding]::new($false,$true))
    $body=[Text.StringBuilder]::new()
    $states=[Collections.Generic.Stack[int]]::new()
    $keep=$true
    foreach($line in ($text -csplit '(?<=\n)')) {
        switch -CaseSensitive ($line.TrimEnd()) {
            '#if RETAIN_LESSON' {$states.Push(1);$keep=$false}
            '#if !RETAIN_LESSON' {$states.Push(1);$keep=$true}
            '#if !ARCHIVE_CHECK' {$states.Push(1);$keep=$true}
            '#else' {if($states.Peek() -eq 1){$keep=!$keep}elseif($keep){[void]$body.Append($line)}}
            '#endif' {if($states.Pop() -eq 1){$keep=$true}elseif($keep){[void]$body.Append($line)}}
            default {if($line.StartsWith('#if ')){$states.Push(0)};if($keep){[void]$body.Append($line)}}
        }
    }
    if($states.Count -or !$keep){throw 'Unclosed source branch'}
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($body.ToString())))
}
