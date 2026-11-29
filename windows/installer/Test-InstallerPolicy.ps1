param(
    [string]$PreviousPayload,
    [string]$UpgradePayload,
    [string]$FixtureDirectory
)

$ErrorActionPreference = 'Stop'
$withUpgradeFixture = $PreviousPayload -or $UpgradePayload -or $FixtureDirectory
if ($withUpgradeFixture -and !($PreviousPayload -and $UpgradePayload -and $FixtureDirectory)) {
    throw 'Specify PreviousPayload, UpgradePayload and a new FixtureDirectory together.'
}
$policyPath = if ($withUpgradeFixture) { Join-Path $UpgradePayload 'InstallerPolicy.ps1' } else { Join-Path $PSScriptRoot 'InstallerPolicy.ps1' }
$tokens = $null; $parseErrors = $null
$policy = [Management.Automation.Language.Parser]::ParseFile($policyPath, [ref]$tokens, [ref]$parseErrors)
if ($parseErrors.Count) { throw ($parseErrors | Out-String) }

# Load only the functions under test. The elevated script entry point and registry code never run here.
foreach ($name in @('Get-RunExecutable', 'Update-InstallerFirewall', 'Install-StagedApplication', 'Assert-ReceiverClosed')) {
    $definition = $policy.Find({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $name}, $false)
    . ([scriptblock]::Create($definition.Extent.Text))
}

$policyState = @{}
$failurePort = ''
$failUpdate = $null
$count = 0
function Assert-Check([bool]$Condition, [string]$Name) {
    if (!$Condition) { throw "FAIL $Name" }
    $script:count++
    Write-Output "PASS $Name"
}

function Get-NetFirewallRule($PolicyStore) {
    if ($PolicyStore -ne 'PersistentStore') { throw 'Wrong policy store' }
    @($policyState.Values)
}

function New-NetFirewallRule($PolicyStore,$Name,$Group,$DisplayName,$Direction,$Action,$Enabled,$Profile,
    $Program,$Protocol,$LocalPort,$RemoteAddress,$LocalAddress,$RemotePort,$EdgeTraversalPolicy,$LooseSourceMapping,$LocalOnlyMapping) {
    if ($PolicyStore -ne 'PersistentStore' -or $policyState.ContainsKey($Name)) { throw 'Unexpected create' }
    if ($LocalPort -eq $failurePort) { throw 'Synthetic create failure' }
    $rule = [pscustomobject]@{ Name = $Name; Group = $Group; DisplayName = $DisplayName; Scope = @{} + $PSBoundParameters }
    $policyState[$Name] = $rule
    $rule
}

function Set-NetFirewallRule($InputObject,$NewDisplayName,$Direction,$Action,$Enabled,$Profile,
    $Program,$Protocol,$LocalPort,$RemoteAddress,$LocalAddress,$RemotePort,$EdgeTraversalPolicy,$LooseSourceMapping,$LocalOnlyMapping) {
    if ($policyState[$InputObject.Name] -ne $InputObject) { throw 'Unexpected update' }
    if ($null -ne $failUpdate) { & $failUpdate $LocalPort $Program }
    $InputObject.DisplayName = $NewDisplayName
    $InputObject.Scope = @{} + $PSBoundParameters
}

function Remove-NetFirewallRule($InputObject) {
    if ($policyState[$InputObject.Name] -ne $InputObject) { throw 'Unexpected removal' }
    $policyState.Remove($InputObject.Name)
}

$program = 'C:\Program Files\rightpad Receiver\app\Rightpad.Receiver.exe'
if (!$withUpgradeFixture -or (Test-Path -LiteralPath (Join-Path $UpgradePayload 'Rightpad.Recovery.exe'))) {
    & {
        $watcher = [pscustomobject]@{ ProcessName='Rightpad.Recovery'; Path=(Join-Path (Split-Path -Parent $program) 'Rightpad.Recovery.exe'); HasExited=$false }
        function Get-Process($Name) { if ($watcher.ProcessName -in $Name) { $watcher } }
        $blocked = $false
        try { Assert-ReceiverClosed $program } catch { $blocked = $_.Exception.Message -like 'Exit the installed rightpad Receiver*' }
        Assert-Check $blocked 'installation waits for an in-flight automatic restart'
        $watcher.Path = 'C:\unrelated\Rightpad.Recovery.exe'
        Assert-ReceiverClosed $program
    }
}
$prefix = 'rightpad.Receiver.{6A323FC3-11CD-4F76-9B71-50EF0AE8F301}'
$rule50000 = "$prefix.50000"
$rule50001 = "$prefix.50001"
$unrelated = [pscustomobject]@{ Name = 'OtherInstallation'; Group = 'Other'; DisplayName = 'rightpad Receiver - Input (UDP 50000)' }
$policyState[$unrelated.Name] = $unrelated

Update-InstallerFirewall Install $program | Out-Null
Assert-Check ($policyState.Count -eq 3) 'first install creates two rules'
foreach ($port in @('50000','50001')) {
    $scope = $policyState["$prefix.$port"].Scope
    Assert-Check ($scope.Program -ceq $program -and $scope.Protocol -eq 'UDP' -and $scope.LocalPort -eq $port -and
        $scope.Profile -eq 'Private' -and $scope.RemoteAddress -eq 'LocalSubnet' -and $scope.Direction -eq 'Inbound' -and
        $scope.Action -eq 'Allow' -and $scope.Enabled -eq 'True' -and $scope.EdgeTraversalPolicy -eq 'Block') "exact rule scope $port"
}

$policyState[$rule50000].Scope.Profile = 'Any'
Update-InstallerFirewall Install $program | Out-Null
Assert-Check ($policyState.Count -eq 3 -and $policyState[$rule50000].Scope.Profile -eq 'Private') 'repair corrects rule without duplication'
Update-InstallerFirewall Uninstall $program | Out-Null
Update-InstallerFirewall Uninstall $program | Out-Null
Assert-Check ($policyState.Count -eq 1 -and $policyState[$unrelated.Name] -eq $unrelated) 'repeated uninstall preserves same-display-name foreign rule'

$foreign = [pscustomobject]@{ Name = $rule50001; Group = 'Foreign owner' }
$policyState[$rule50001] = $foreign
$failed = $false
try { Update-InstallerFirewall Install $program | Out-Null }
catch { $failed = $_.Exception.Message -like 'Firewall rule name already in use:*' }
Assert-Check ($failed -and $policyState.Count -eq 2) 'reserved name collision stops install before changes'
Update-InstallerFirewall Uninstall $program | Out-Null
Assert-Check ($policyState[$rule50001] -eq $foreign) 'uninstall preserves foreign rule at reserved name'
$policyState.Remove($rule50001)

$failurePort = '50001'
$failed = $false
try { Update-InstallerFirewall Install $program | Out-Null }
catch { $failed = $_.Exception.Message -eq 'Synthetic create failure' }
Assert-Check ($failed -and $policyState.Count -eq 1) 'failed second create rolls back newly created first rule'
$failurePort = ''
Update-InstallerFirewall Install $program | Out-Null
Assert-Check ($policyState.Count -eq 3) 'retry after failure recreates both rules'

Assert-Check ((Get-RunExecutable ('"' + $program + '"')) -ceq $program) 'exact Receiver startup command'
Assert-Check ((Get-RunExecutable ('  "' + $program.ToUpperInvariant() + '" --example')) -ieq $program) 'quoted executable authority with arguments and case changes'
Assert-Check ((Get-RunExecutable $program) -ceq $program) 'bare absolute startup path with spaces'
foreach ($other in @('"C:\rightpad\windows\Rightpad.Receiver.exe"', ('"' + $program + '.other"'),
    ('"' + $program + '".other'), '"Rightpad.Receiver.exe"', ('cmd.exe /c "' + $program + '"'))) {
    Assert-Check ((Get-RunExecutable $other) -ine $program) "preserve unrelated startup command $other"
}

if ($withUpgradeFixture) {
    function Get-PayloadFingerprint([string]$Directory) {
        $root = (Resolve-Path -LiteralPath $Directory).ProviderPath.TrimEnd('\')
        $entries = @(Get-ChildItem -LiteralPath $root -Recurse -File | Sort-Object FullName | ForEach-Object {
            '{0}|{1}|{2}' -f $_.FullName.Substring($root.Length + 1), $_.Length, (Get-FileHash -LiteralPath $_.FullName).Hash
        })
        $sha256 = [Security.Cryptography.SHA256]::Create()
        try { [BitConverter]::ToString($sha256.ComputeHash([Text.Encoding]::UTF8.GetBytes($entries -join "`n"))).Replace('-', '') }
        finally { $sha256.Dispose() }
    }

    if (Test-Path -LiteralPath $FixtureDirectory) { throw 'Use a new fixture directory.' }
    $fixture = (New-Item -ItemType Directory -Path $FixtureDirectory).FullName
    $fixtureRoot = (New-Item -ItemType Directory -Path (Join-Path $fixture 'product')).FullName
    $localData = (New-Item -ItemType Directory -Path (Join-Path $fixture 'LocalAppData\rightpad')).FullName
    $settings = Join-Path $localData 'settings.json'
    [IO.File]::WriteAllText($settings, "{`"futureFixtureField`":true}`r`n")
    $settingsHash = (Get-FileHash -LiteralPath $settings).Hash
    $app = Join-Path $fixtureRoot 'app'
    $incoming = Join-Path $fixtureRoot 'incoming'
    $previous = Join-Path $fixtureRoot 'previous'
    $fixtureExe = Join-Path $app 'Rightpad.Receiver.exe'
    $oldHash = Get-PayloadFingerprint $PreviousPayload
    $upgradeHash = Get-PayloadFingerprint $UpgradePayload
    Assert-Check ($oldHash -cne $upgradeHash) 'the two versioned payloads are distinct'

    # The original Setup's firewall function also runs against the same in-memory cmdlets.
    $oldPolicy = [Management.Automation.Language.Parser]::ParseFile((Join-Path $PreviousPayload 'InstallerPolicy.ps1'), [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count) { throw ($parseErrors | Out-String) }
    $findFirewall = {param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Update-InstallerFirewall'}
    $originalFirewall = $oldPolicy.Find($findFirewall, $false).Extent.Text
    $originalDefinition = $originalFirewall -replace '^function Update-InstallerFirewall', 'function Update-OriginalInstallerFirewall'
    . ([scriptblock]::Create($originalDefinition))

    $policyState.Clear()
    $policyState[$unrelated.Name] = $unrelated
    $foreignBefore = $unrelated | ConvertTo-Json -Compress
    Copy-Item -LiteralPath $PreviousPayload -Destination $app -Recurse
    Update-OriginalInstallerFirewall Install $fixtureExe | Out-Null
    Copy-Item -LiteralPath $UpgradePayload -Destination $incoming -Recurse

    $failUpdate = {
        param($port, $exe)
        if ($port -eq '50001') {
            Assert-Check ((Get-PayloadFingerprint $app) -eq $upgradeHash -and (Get-PayloadFingerprint $previous) -eq $oldHash) 'injected firewall failure occurs after the new files become active'
            throw 'Synthetic firewall update failure at UDP 50001'
        }
    }
    $failed = $false
    try { Install-StagedApplication $fixtureExe }
    catch { $failed = $_.Exception.Message -like 'Install failed. Previous application files restored.*Synthetic firewall update failure*' }
    Assert-Check $failed 'failed upgrade reports both firewall error and automatic restoration'
    Assert-Check ((Get-PayloadFingerprint $app) -eq $oldHash -and !(Test-Path -LiteralPath $previous)) 'automatic recovery restores the complete original payload byte for byte'
    Assert-Check ((Get-FileHash -LiteralPath $settings).Hash -eq $settingsHash -and $policyState.Count -eq 3 -and
        ($policyState[$unrelated.Name] | ConvertTo-Json -Compress) -ceq $foreignBefore) 'failed upgrade preserves settings and unrelated firewall rule'

    $failUpdate = $null
    Install-StagedApplication $fixtureExe | Out-Null
    Assert-Check ((Get-PayloadFingerprint $app) -eq $upgradeHash -and (Get-PayloadFingerprint $previous) -eq $oldHash) 'retry installs the complete upgrade and keeps the previous app until registration'
    Assert-Check ($policyState.Count -eq 3 -and $policyState[$rule50000].Scope.Program -eq $fixtureExe -and
        $policyState[$rule50001].Scope.Program -eq $fixtureExe -and (Get-FileHash -LiteralPath $settings).Hash -eq $settingsHash) 'successful upgrade preserves both rule identities, program path and settings'

    # Reapply the original package using its staging order and original firewall function.
    [IO.Directory]::Move($previous, (Join-Path $fixture 'upgrade-backup'))
    Copy-Item -LiteralPath $PreviousPayload -Destination $incoming -Recurse
    [IO.Directory]::Move($app, $previous)
    [IO.Directory]::Move($incoming, $app)
    Update-OriginalInstallerFirewall Install $fixtureExe | Out-Null
    Assert-Check ((Get-PayloadFingerprint $app) -eq $oldHash -and $policyState.Count -eq 3 -and
        ($policyState[$unrelated.Name] | ConvertTo-Json -Compress) -ceq $foreignBefore -and
        (Get-FileHash -LiteralPath $settings).Hash -eq $settingsHash) 'original payload and policy can be reapplied without altering settings or foreign rules'

    Update-InstallerFirewall Uninstall $fixtureExe | Out-Null
    Assert-Check ($policyState.Count -eq 1 -and ($policyState[$unrelated.Name] | ConvertTo-Json -Compress) -ceq $foreignBefore -and
        (Get-FileHash -LiteralPath $settings).Hash -eq $settingsHash) 'uninstall policy removes two owned rules and preserves the foreign rule and settings fixture'
    Write-Output "Recovered 0.1.0.1 payload: $app"
    Write-Output "Previous payload fingerprint: $oldHash"
    Write-Output "Upgrade payload fingerprint: $upgradeHash"
}
Write-Output "RESULT $count installer policy checks passed (in-memory firewall, path comparison and optional payload fixture)."
