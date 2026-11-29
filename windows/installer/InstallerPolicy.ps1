param(
    [Parameter(Mandatory)][ValidateSet('Install', 'Uninstall')][string]$Action,
    [Parameter(Mandatory)][string]$Receiver
)

$ErrorActionPreference = 'Stop'
$env:PSModulePath = "$PSHOME\Modules"

function Get-RunExecutable([string]$Command) {
    if ([string]::IsNullOrWhiteSpace($Command)) { return }
    $trimmed = $Command.Trim()
    if ($trimmed.StartsWith('"')) {
        if ($trimmed -notmatch '^"([^"\r\n]+)"(?:\s|$)') { return }
        $trimmed = $Matches[1]
    }
    if ($trimmed -notmatch '^[A-Za-z]:[\\/]' -or $trimmed.Contains('"')) { return }
    try { [IO.Path]::GetFullPath($trimmed) } catch [ArgumentException] { }
}

function Remove-InstalledStartup([string]$Program) {
    $users = [Microsoft.Win32.RegistryKey]::OpenBaseKey('Users', 'Registry64')
    try {
        foreach ($sid in $users.GetSubKeyNames()) {
            if ($sid -notmatch '^S-1-(5-21|12-1)(-\d+)+$') { continue }
            $key = $users.OpenSubKey("$sid\Software\Microsoft\Windows\CurrentVersion\Run", $true)
            if ($null -eq $key) { continue }
            try {
                $name = 'rightpad Receiver'
                $command = $key.GetValue($name, $null, 'DoNotExpandEnvironmentNames')
                if ($command -is [string] -and (Get-RunExecutable $command) -ieq $Program -and
                    $key.GetValue($name, $null, 'DoNotExpandEnvironmentNames') -ceq $command) {
                    $key.DeleteValue($name, $false)
                    Write-Output 'Removed a loaded user profile startup entry for this installation.'
                }
            } finally { $key.Dispose() }
        }
    } finally { $users.Dispose() }
}

function Assert-ReceiverClosed([string]$Program) {
    $hosts = @($Program, (Join-Path (Split-Path -Parent $Program) 'Rightpad.Recovery.exe'))
    foreach ($process in Get-Process -Name 'Rightpad.Receiver','Rightpad.Recovery' -ErrorAction SilentlyContinue) {
        if (!$process.HasExited -and (!$process.Path -or $process.Path -in $hosts)) {
            throw 'Exit the installed rightpad Receiver using its tray menu first.'
        }
    }
}

function Update-InstallerFirewall([string]$Operation, [string]$Program) {
    $store = 'PersistentStore'
    $owner = 'rightpad Receiver Setup {6A323FC3-11CD-4F76-9B71-50EF0AE8F301}'
    $prefix = 'rightpad.Receiver.{6A323FC3-11CD-4F76-9B71-50EF0AE8F301}'
    $ports = [ordered]@{'50000' = 'Input'; '50001' = 'Discovery'}
    $existing = @{}
    foreach ($rule in Get-NetFirewallRule -PolicyStore $store) {
        if ($rule.Name -in @("$prefix.50000", "$prefix.50001")) {
            if ($rule.Group -ceq $owner) { $existing[$rule.Name] = $rule }
            elseif ($Operation -eq 'Install') { throw "Firewall rule name already in use: $($rule.Name)" }
        }
    }

    if ($Operation -eq 'Uninstall') {
        foreach ($rule in $existing.Values) {
            Remove-NetFirewallRule -InputObject $rule
            Write-Output "Removed $($rule.Name)."
        }
        return
    }

    $created = @()
    try {
        foreach ($port in $ports.Keys) {
            $name = "$prefix.$port"
            $display = "rightpad Receiver - $($ports[$port]) (UDP $port)"
            $scope = @{
                Direction = 'Inbound'; Action = 'Allow'; Enabled = 'True'; Profile = 'Private'
                Program = $Program; Protocol = 'UDP'; LocalPort = $port; RemoteAddress = 'LocalSubnet'
                LocalAddress = 'Any'; RemotePort = 'Any'; EdgeTraversalPolicy = 'Block'
                LooseSourceMapping = $false; LocalOnlyMapping = $false
            }
            if ($existing.ContainsKey($name)) {
                Set-NetFirewallRule -InputObject $existing[$name] -NewDisplayName $display @scope
            } else {
                $created += New-NetFirewallRule -PolicyStore $store -Name $name -Group $owner -DisplayName $display @scope
            }
            Write-Output "Configured UDP $port for Private, LocalSubnet and $Program."
        }
    } catch {
        $failure = $_
        foreach ($rule in $created) {
            try { Remove-NetFirewallRule -InputObject $rule }
            catch { Write-Warning "Could not roll back rule $($rule.Name): $_" }
        }
        throw $failure
    }
}

function Install-StagedApplication([string]$Program) {
    $app = Split-Path $Program -Parent
    $root = Split-Path $app -Parent
    $incoming = Join-Path $root 'incoming'
    $previous = Join-Path $root 'previous'
    $replace = [IO.Directory]::Exists($app)
    if ($replace) { [IO.Directory]::Move($app, $previous) }

    $promoted = $false
    try {
        [IO.Directory]::Move($incoming, $app)
        $promoted = $true
        Update-InstallerFirewall Install $Program
    } catch {
        $failure = $_.Exception.Message
        try {
            if ($promoted) { [IO.Directory]::Move($app, $incoming) }
            if ($replace) { [IO.Directory]::Move($previous, $app) }
        } catch {
            throw "Install failed: $failure. Automatic restoration failed: $($_.Exception.Message)"
        }
        if ($replace) { throw "Install failed. Previous application files restored. $failure" }
        throw "Install failed. $failure"
    }
}

try {
    # Constrain policy and registry operations to the machine-wide install path.
    $expected = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'rightpad Receiver\app\Rightpad.Receiver.exe'
    if ($Receiver -ine $expected) { throw 'Unexpected Receiver installation path.' }
    Assert-ReceiverClosed $Receiver
    Import-Module (Join-Path $PSHOME 'Modules\NetSecurity\NetSecurity.psd1') -ErrorAction Stop
    if ($Action -eq 'Install') {
        Install-StagedApplication $Receiver
    } else {
        Update-InstallerFirewall Uninstall $Receiver
        Remove-InstalledStartup $Receiver
    }
    exit 0
} catch {
    Write-Output $_.Exception.Message
    exit 1
}
