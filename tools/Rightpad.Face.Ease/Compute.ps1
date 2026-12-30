function Assert-EaseIdle {
    # Guard against starting the short offline fit during game load.
    $query=& "$env:SystemRoot\System32\nvidia-smi.exe" --query-gpu=name,utilization.gpu,memory.used --format=csv,noheader,nounits
    if($LASTEXITCODE -or @($query).Count -ne 1 -or $query -notmatch '^NVIDIA GeForce RTX 4080 SUPER, (\d+), (\d+)$' -or
        [int]$Matches[1] -gt 25 -or [int]$Matches[2] -gt 6000 -or (Get-Process -Name Cyberpunk2077 -ErrorAction SilentlyContinue)){
        throw 'Offline GPU unavailable or busy'
    }
}
