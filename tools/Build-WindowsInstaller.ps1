param(
    [Parameter(Mandatory)][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+\.\d+$')][string]$Version,
    [Parameter(Mandatory)][string]$NativeDirectory,
    [Parameter(Mandatory)][string]$MakeNsis,
    [string]$ArtifactRoot = '',
    [string]$DotNet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$repo = $script:RightpadSourceRoot
$root = Get-RightpadArtifactRoot $ArtifactRoot
$dotnetVersion = (Get-Content -LiteralPath (Join-Path $repo 'global.json') -Raw | ConvertFrom-Json).sdk.version
$runtimeVersion = '10.0.15'
$nsisVersion = 'v3.13'
$nativeNames = @('Rightpad.VirtualHid.dll', 'libvirtualhid-LICENSE.txt', 'lizardbyte-common-LICENSE.txt')
$dotnetPath = (Get-Command -Name $DotNet -CommandType Application | Select-Object -First 1).Source
$makeNsisPath = (Resolve-Path -LiteralPath $MakeNsis).ProviderPath
$nativeSource = (Resolve-Path -LiteralPath $NativeDirectory).ProviderPath

function Get-FileRecord([string]$Directory, [string]$RelativePath) {
    $file = Get-Item -LiteralPath (Join-Path $Directory $RelativePath)
    if ($file.PSIsContainer -or $file.Length -eq 0) { throw "Expected a nonempty file: $($file.FullName)" }
    [ordered]@{ path = $RelativePath.Replace('\', '/'); bytes = $file.Length; sha256 = (Get-FileHash -LiteralPath $file.FullName).Hash }
}

function Invoke-Recorded([string]$Command, [string[]]$Arguments, [string]$Log) {
    # Windows PowerShell 5.1 wraps native stderr as an error record even on exit 0.
    $ErrorActionPreference = 'Continue'
    & $Command @Arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence $Log) -ErrorAction Stop
    if ($LASTEXITCODE -ne 0) { throw "$Command failed ($LASTEXITCODE). See $evidence\$Log" }
}

function Assert-X64Pe([string]$Path) {
    $reader = New-Object IO.BinaryReader ([IO.File]::OpenRead($Path))
    try {
        if ($reader.ReadUInt16() -ne 0x5a4d) { throw "Missing DOS header: $Path" }
        $reader.BaseStream.Position = 0x3c
        $reader.BaseStream.Position = $reader.ReadUInt32()
        if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) {
            throw "Expected an x64 PE file: $Path"
        }
    } finally { $reader.Dispose() }
}

function Save-License([string]$Name, [string]$Uri, [string]$Sha256) {
    $path = Join-Path $licenses $Name
    & curl.exe --fail --location --silent --show-error --max-time 45 --output $path $Uri
    if ($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $path).Hash -ne $Sha256) {
        throw "Could not verify upstream license: $Uri"
    }
    [ordered]@{ path = "licenses/$Name"; url = $Uri; sha256 = $Sha256 }
}

Push-Location $repo
$previousCliHome = $env:DOTNET_CLI_HOME
$previousCertSetting = $env:DOTNET_GENERATE_ASPNET_CERTIFICATE
$previousTelemetry = $env:DOTNET_CLI_TELEMETRY_OPTOUT
$previousNoLogo = $env:DOTNET_NOLOGO
try {
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    if ((& $dotnetPath --version) -ne $dotnetVersion -or $LASTEXITCODE -ne 0) { throw "Use .NET SDK $dotnetVersion." }
    if ((& $makeNsisPath /VERSION) -ne $nsisVersion -or $LASTEXITCODE -ne 0) { throw "Use NSIS $nsisVersion." }
    $taskDirectory = New-RightpadTask $Task $root
    $env:DOTNET_CLI_HOME = Join-Path $taskDirectory 'cli-home'
    $evidence = Join-Path $taskDirectory 'evidence'
    $candidate = Join-Path $taskDirectory 'candidate\Installer'
    if (Test-Path -LiteralPath $candidate) { throw 'Installer candidate exists. Choose a fresh task identity.' }
    $payload = New-RightpadDirectory (Join-Path $candidate 'payload')
    $licenses = New-RightpadDirectory (Join-Path $payload 'licenses')
    $nuget = Join-Path $taskDirectory 'nuget'
    $nativeStage = New-RightpadDirectory (Join-Path $root "builds\native\$Task\Release\bin")

    $head = & git rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the Git base of this worktree.' }
    $sourcePaths = @(& git -c core.quotepath=false ls-files --cached --others --exclude-standard -- `
        global.json Directory.Build.props Directory.Build.targets artifact-root.txt tools/ArtifactPaths.ps1 `
        tools/Build-WindowsInstaller.ps1 tools/Invoke-Development.ps1 windows/Rightpad.Receiver `
        windows/Rightpad.Receiver.Tests windows/native/Rightpad.VirtualHid windows/tools/BuildVirtualHid.ps1 `
        windows/tools/RightpadReceiverTask.ps1 windows/installer)
    if ($LASTEXITCODE -ne 0 -or !$sourcePaths.Count) { throw 'Could not enumerate build sources.' }
    $sourceFiles = @($sourcePaths | Sort-Object -Unique | ForEach-Object { Get-FileRecord $repo $_ })
    $snapshot = Join-Path $evidence 'build-source.zip'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($snapshot, 'Create')
    try {
        foreach ($file in $sourceFiles) {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $repo $file.path), $file.path)
        }
    } finally { $archive.Dispose() }

    $nativeFiles = @(foreach ($name in $nativeNames) {
        $record = Get-FileRecord $nativeSource $name
        $destination = Join-Path $nativeStage $name
        if (Test-Path -LiteralPath $destination) {
            if ((Get-FileHash -LiteralPath $destination).Hash -ne $record.sha256) { throw "Native staging conflict: $destination" }
        } else {
            Copy-Item -LiteralPath (Join-Path $nativeSource $name) -Destination $destination
        }
        $record
    })
    Assert-X64Pe (Join-Path $nativeStage $nativeNames[0])

    $project = Join-Path $repo 'windows\Rightpad.Receiver\Rightpad.Receiver.csproj'
    Invoke-Recorded $dotnetPath @('publish', $project, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
        '--source', 'https://api.nuget.org/v3/index.json', '-o', $payload, '-m:1',
        "-p:RightpadArtifactsRoot=$root", "-p:RightpadArtifactScope=$Task", "-p:RestorePackagesPath=$nuget",
        '-p:RightpadReuseNative=true', "-p:RuntimeFrameworkVersion=$runtimeVersion", '-p:PublishTrimmed=false',
        '-p:PublishSingleFile=false', '-p:DebugType=none', '-p:DebugSymbols=false') 'windows-publish.log'

    foreach ($name in @('Rightpad.Receiver.exe','Rightpad.Recovery.exe','Rightpad.VirtualHid.dll','coreclr.dll','hostfxr.dll','hostpolicy.dll')) {
        Assert-X64Pe (Join-Path $payload $name)
    }
    foreach ($name in @('Rightpad.Receiver.dll','PresentationFramework.dll','PresentationCore.dll','WindowsBase.dll',
        'System.Windows.Forms.dll','wpfgfx_cor3.dll','Rightpad.Receiver.deps.json')) {
        $null = Get-FileRecord $payload $name
    }
    foreach ($file in $nativeFiles) {
        if ((Get-FileRecord $payload $file.path).sha256 -ne $file.sha256) { throw "Published native input mismatch: $($file.path)" }
    }
    $runtime = Get-Content -LiteralPath (Join-Path $payload 'Rightpad.Receiver.runtimeconfig.json') -Raw | ConvertFrom-Json
    $frameworks = @($runtime.runtimeOptions.includedFrameworks)
    if ($frameworks.Count -ne 2 -or @($frameworks | Where-Object version -ne $runtimeVersion).Count -or
        $frameworks.name -notcontains 'Microsoft.NETCore.App' -or $frameworks.name -notcontains 'Microsoft.WindowsDesktop.App') {
        throw "The payload must contain both $runtimeVersion frameworks."
    }

    $apphostTemplate = Get-FileRecord (Split-Path $dotnetPath -Parent) "packs/Microsoft.NETCore.App.Host.win-x64/$runtimeVersion/runtimes/win-x64/native/apphost.exe"
    $packNames = @('microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64')
    $packs = @(foreach ($name in $packNames) { Get-FileRecord $nuget "$name/$runtimeVersion/$name.$runtimeVersion.nupkg" })
    $corePack = Join-Path $nuget "$($packNames[0])\$runtimeVersion"
    $desktopPack = Join-Path $nuget "$($packNames[1])\$runtimeVersion"
    Copy-Item -LiteralPath (Join-Path $corePack 'LICENSE.TXT') -Destination (Join-Path $licenses 'dotnet-runtime-MIT.txt')
    Copy-Item -LiteralPath (Join-Path $corePack 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $licenses 'dotnet-runtime-third-party-notices.txt')
    Copy-Item -LiteralPath (Join-Path $desktopPack 'LICENSE') -Destination (Join-Path $licenses 'dotnet-desktop-MIT.txt')
    Copy-Item -LiteralPath (Join-Path (Split-Path $makeNsisPath -Parent) 'COPYING') -Destination (Join-Path $licenses 'NSIS-COPYING.txt')
    $upstream = @(
        Save-License 'dotnet-library-license.txt' "https://raw.githubusercontent.com/dotnet/runtime/v$runtimeVersion/src/installer/pkg/LICENSE-MSFT.TXT" 'C50E462F7D9D966B50F4A9874CCFB896B83455AC0D2E7F30AAF4BB7AD5FBD12A'
        Save-License 'wpf-third-party-notices.txt' "https://raw.githubusercontent.com/dotnet/wpf/v$runtimeVersion/THIRD-PARTY-NOTICES.TXT" 'D23DBA2FEE20C6B59D8F7088EE9ED372459C952A319B7CA90F3EEC370CC76EB9'
        Save-License 'winforms-third-party-notices.txt' "https://raw.githubusercontent.com/dotnet/winforms/v$runtimeVersion/THIRD-PARTY-NOTICES.TXT" '5A412B38EFAE0B162DC0893B319023F4CD14A8985A0F9F9AE01AC052B37A36EB'
    )
    @(
        'Microsoft .NET licensing on Windows (including D3DCompiler_47_cor3.dll):'
        'https://github.com/dotnet/core/blob/main/license-information-windows.md'
        'Microsoft Windows SDK License:'
        'https://learn.microsoft.com/legal/windows-sdk/license'
    ) | Set-Content -LiteralPath (Join-Path $licenses 'windows-sdk-license-reference.txt') -Encoding ASCII
    Copy-Item -LiteralPath (Join-Path $repo 'windows\installer\InstallerPolicy.ps1') -Destination $payload

    Add-Type -AssemblyName System.IO.Compression
    $archive = [IO.Compression.ZipFile]::OpenRead($snapshot)
    try {
        foreach ($file in $sourceFiles) {
            $stream = $archive.GetEntry($file.path).Open()
            try { $archivedHash = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
            if ($archivedHash -ne $file.sha256 -or (Get-FileRecord $repo $file.path).sha256 -ne $file.sha256) {
                throw "Source changed during packaging: $($file.path)"
            }
        }
    } finally { $archive.Dispose() }

    $setupName = "rightpad-Receiver-$Version-win-x64-Setup.exe"
    $setup = Join-Path $candidate $setupName
    $setupSource = Join-Path $repo 'windows\installer\ReceiverSetup.nsi'
    Invoke-Recorded $makeNsisPath @('/NOCONFIG','/WX','/V3',"/DVERSION=$Version", "/DPAYLOAD=$payload", "/DSETUP_EXE=$setup", $setupSource) 'nsis-build.log'
    $files = @(Get-ChildItem -LiteralPath $payload -File -Recurse | Sort-Object FullName | ForEach-Object {
        Get-FileRecord $payload $_.FullName.Substring($payload.Length + 1)
    })
    $installer = Get-FileRecord $candidate $setupName
    [ordered]@{
        version = $Version; platform = 'Windows 11 x64'; installer = $installer
        source = [ordered]@{ head = $head; kind = 'working tree'; archive = (Get-FileRecord $evidence 'build-source.zip'); files = $sourceFiles }
        dotnet = [ordered]@{ sdk = $dotnetVersion; runtime = $runtimeVersion; selfContained = $true; sdkApphostTemplate = $apphostTemplate; packages = $packs }
        nsis = [ordered]@{ version = $nsisVersion; compilerSha256 = (Get-FileHash -LiteralPath $makeNsisPath).Hash }
        native = [ordered]@{ directory = $nativeSource; libvirtualhid = '53e1a949fc0784af716b782ddfa6c647cafd1f05'; common = 'f9d91e1d29b7473f58e43acde4579da4e56c4abe'; files = $nativeFiles }
        upstreamLicenses = $upstream
        payload = $files
    } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $candidate 'manifest.json') -Encoding UTF8
    "$($installer.sha256)  $setupName" | Set-Content -LiteralPath (Join-Path $candidate 'SHA256SUMS.txt') -Encoding ASCII
    Get-Item -LiteralPath $setup
} finally {
    $env:DOTNET_CLI_HOME = $previousCliHome
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = $previousCertSetting
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = $previousTelemetry
    $env:DOTNET_NOLOGO = $previousNoLogo
    Pop-Location
}
