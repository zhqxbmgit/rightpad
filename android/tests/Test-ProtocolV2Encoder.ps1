param([string]$ArtifactRoot = '', [string]$Scope = 'local')
$ErrorActionPreference = 'Stop'
$androidRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path (Split-Path $androidRoot -Parent) 'tools\ArtifactPaths.ps1')
Assert-RightpadPathSegment $Scope
$outputDirectory = Join-Path (Get-RightpadArtifactRoot $ArtifactRoot) "builds\android\$Scope\jvm-tests"
$null = New-RightpadDirectory $outputDirectory
$sourceDirectory = Join-Path $androidRoot 'app/src/main/java/com/rightpad/capture'
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
$javacPath = if ($env:JAVA_HOME) { Join-Path $env:JAVA_HOME 'bin/javac.exe' } else { 'javac' }
$javaPath = if ($env:JAVA_HOME) { Join-Path $env:JAVA_HOME 'bin/java.exe' } else { 'java' }
& $javacPath --release 17 -encoding UTF-8 -d $outputDirectory (Join-Path $sourceDirectory 'DrivingContactProtocol.java')
if ($LASTEXITCODE -ne 0) { throw 'Driving contact protocol compilation failed.' }
& $javacPath --release 17 -encoding UTF-8 -d $outputDirectory (Join-Path $sourceDirectory 'HandRole.java') (Join-Path $PSScriptRoot 'HandRoleTest.java')
if ($LASTEXITCODE -ne 0) { throw 'Hand role test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.HandRoleTest
if ($LASTEXITCODE -ne 0) { throw 'Hand role tests failed.' }
# Bind the whole Activity to host fakes without changing method bodies or shadowing other JVM tests.
$activityOutput = Join-Path $outputDirectory 'activity'
$null = New-RightpadDirectory $activityOutput
$activity = Get-Content -Raw -Encoding UTF8 (Join-Path $sourceDirectory 'MainActivity.java')
$activity = $activity -creplace '(?m)^import android\.[\w.]+;\r?\n', '' -creplace '\bandroid\.(?:[a-z]+\.)+([A-Z])', '$1'
$activityFile = Join-Path $activityOutput 'MainActivity.java'
[IO.File]::WriteAllText($activityFile, $activity)
& $javacPath --release 17 -encoding UTF-8 -d $activityOutput $activityFile (Join-Path $sourceDirectory 'HandRole.java') (Join-Path $PSScriptRoot 'fixtures/activity/ActivityFakes.java') (Join-Path $PSScriptRoot 'fixtures/activity/ActivityLifecycleTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Activity lifecycle compilation failed.' }
& $javaPath -cp $activityOutput com.rightpad.capture.ActivityLifecycleTests
if ($LASTEXITCODE -ne 0) { throw 'Activity lifecycle tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -d $outputDirectory (Join-Path $PSScriptRoot 'stubs/android/os/Looper.java') (Join-Path $PSScriptRoot 'stubs/android/os/Handler.java') (Join-Path $sourceDirectory 'TouchCancellation.java')
if ($LASTEXITCODE -ne 0) { throw 'Cancellation support compilation failed.' }
& $javacPath --release 17 -encoding UTF-8 -d $outputDirectory (Join-Path $sourceDirectory 'ControlRect.java') (Join-Path $sourceDirectory 'ModeFixedRegions.java') (Join-Path $sourceDirectory 'ModeContactStream.java') (Join-Path $PSScriptRoot 'ModeContactTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Mode contact compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.ModeContactTests
if ($LASTEXITCODE -ne 0) { throw 'Mode contact tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'ModeFixedRegionsTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Mode fixed regions compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.ModeFixedRegionsTests
if ($LASTEXITCODE -ne 0) { throw 'Mode fixed regions tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -d $outputDirectory (Join-Path $sourceDirectory 'ControlRect.java') (Join-Path $sourceDirectory 'RemoteLayoutProtocol.java') (Join-Path $sourceDirectory 'LayoutCoverage.java') (Join-Path $sourceDirectory 'RemoteLayoutSession.java')
if ($LASTEXITCODE -ne 0) { throw 'Remote layout test compilation failed.' }
& $javacPath --release 17 -encoding UTF-8 -d $outputDirectory (Join-Path $androidRoot 'app/src/androidTest/java/com/rightpad/capture/LayoutTestFileGuard.java') (Join-Path $PSScriptRoot 'LayoutTestFileGuardTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Layout file guard test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.LayoutTestFileGuardTests
if ($LASTEXITCODE -ne 0) { throw 'Layout file guard tests failed.' }
& $javacPath --release 17 -d $outputDirectory (Join-Path $sourceDirectory 'TouchSample.java') (Join-Path $sourceDirectory 'ProtocolV2Encoder.java') (Join-Path $PSScriptRoot 'ProtocolV2EncoderTest.java')
if ($LASTEXITCODE -ne 0) { throw 'Encoder test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.ProtocolV2EncoderTest
if ($LASTEXITCODE -ne 0) { throw 'Encoder tests failed.' }
& $javacPath --release 17 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'stubs/android/util/Log.java') (Join-Path $sourceDirectory 'SlideControlGesture.java') (Join-Path $sourceDirectory 'ControlConfigProtocol.java') (Join-Path $sourceDirectory 'ControlConfigCache.java') (Join-Path $sourceDirectory 'GamepadState.java') (Join-Path $sourceDirectory 'GamepadStateSubmission.java') (Join-Path $sourceDirectory 'GamepadProtocol.java') (Join-Path $sourceDirectory 'GamepadSendState.java') (Join-Path $sourceDirectory 'HeartbeatSchedule.java') (Join-Path $sourceDirectory 'MotionProfileProtocol.java') (Join-Path $sourceDirectory 'TouchRecordWriter.java') (Join-Path $sourceDirectory 'TouchSampleLogger.java') (Join-Path $sourceDirectory 'TouchDiagnostics.java') (Join-Path $sourceDirectory 'UdpTouchSender.java') (Join-Path $PSScriptRoot 'UdpTouchSenderTest.java')
if ($LASTEXITCODE -ne 0) { throw 'Sender test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.UdpTouchSenderTest
if ($LASTEXITCODE -ne 0) { throw 'Sender tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'DrivingContactTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Driving contact tests compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.DrivingContactTests
if ($LASTEXITCODE -ne 0) { throw 'Driving contact tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'TouchDiagnosticsTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Touch diagnostics compilation failed.' }
$diagnosticFixtures = Join-Path $outputDirectory ('diagnostic-fixtures-' + [guid]::NewGuid().ToString('N'))
& $javaPath -cp $outputDirectory com.rightpad.capture.TouchDiagnosticsTests $androidRoot $diagnosticFixtures
if ($LASTEXITCODE -ne 0) { throw 'Touch diagnostics tests failed.' }
& $javacPath --release 17 -cp $outputDirectory -d $outputDirectory (Join-Path $sourceDirectory 'BatteryDisplay.java') (Join-Path $sourceDirectory 'TopToolLayout.java') (Join-Path $sourceDirectory 'PowerGestureTracker.java') (Join-Path $PSScriptRoot 'UiStatusAndPowerTest.java')
if ($LASTEXITCODE -ne 0) { throw 'UI status/power test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.UiStatusAndPowerTest
if ($LASTEXITCODE -ne 0) { throw 'UI status/power tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $sourceDirectory 'DiscoveryProtocol.java') (Join-Path $sourceDirectory 'DiscoverySelection.java') (Join-Path $sourceDirectory 'DiscoveryBroadcasts.java') (Join-Path $sourceDirectory 'DiscoverySchedule.java') (Join-Path $sourceDirectory 'ConnectionDisplay.java') (Join-Path $PSScriptRoot 'DiscoveryTest.java')
if ($LASTEXITCODE -ne 0) { throw 'Discovery test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.DiscoveryTest
if ($LASTEXITCODE -ne 0) { throw 'Discovery tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $sourceDirectory 'HapticFeedbackProtocol.java') (Join-Path $sourceDirectory 'HapticFeedbackGate.java') (Join-Path $PSScriptRoot 'HapticFeedbackTest.java')
if ($LASTEXITCODE -ne 0) { throw 'Haptic test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.HapticFeedbackTest
if ($LASTEXITCODE -ne 0) { throw 'Haptic tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'stubs/android/os/Looper.java') (Join-Path $PSScriptRoot 'stubs/android/os/Handler.java') (Join-Path $sourceDirectory 'TouchpadClickFeedback.java') (Join-Path $sourceDirectory 'StatusProtocol.java') (Join-Path $sourceDirectory 'HapticFeedbackListener.java') (Join-Path $PSScriptRoot 'HapticListenerTest.java') (Join-Path $PSScriptRoot 'TouchpadClickFeedbackTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Haptic listener test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.HapticListenerTest
if ($LASTEXITCODE -ne 0) { throw 'Haptic listener tests failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.TouchpadClickFeedbackTests
if ($LASTEXITCODE -ne 0) { throw 'Touchpad click feedback tests failed.' }

$controlSources = @('ControlRect', 'SlideControlGesture', 'ScreenControlFeedback', 'ScreenControlDefinition', 'ScreenControlInstance', 'ScreenControlRouter', 'ScreenControlLayoutStore', 'ScreenControlLayoutEditor') | ForEach-Object { Join-Path $sourceDirectory ($_ + '.java') }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory $controlSources (Join-Path $PSScriptRoot 'ScreenControlsTest.java')
if ($LASTEXITCODE -ne 0) { throw 'Screen controls test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.ScreenControlsTest
if ($LASTEXITCODE -ne 0) { throw 'Screen controls tests failed.' }
$peerDirectory = Join-Path $androidRoot '..\windows\Rightpad.Receiver.Tests\Fixtures'
$layoutPeer = Join-Path $peerDirectory 'LayoutPeer.java'
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'RemoteLayoutTests.java') $layoutPeer
if ($LASTEXITCODE -ne 0) { throw 'Remote layout test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.RemoteLayoutTests
if ($LASTEXITCODE -ne 0) { throw 'Remote layout tests failed.' }

# Isolate the fake View and sender from the production JVM sender classes.
$bridgeFixture = Join-Path $outputDirectory 'layout-bridge-fixture'
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $bridgeFixture (Join-Path $sourceDirectory 'RemoteLayoutBridge.java') (Join-Path $PSScriptRoot 'fixtures/layout/SystemClock.java') (Join-Path $PSScriptRoot 'fixtures/layout/RemoteLayoutBridgeTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Layout bridge fixture compilation failed.' }
& $javaPath -cp "$bridgeFixture$([IO.Path]::PathSeparator)$outputDirectory" com.rightpad.capture.RemoteLayoutBridgeTests
if ($LASTEXITCODE -ne 0) { throw 'Layout bridge tests failed.' }

& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $sourceDirectory 'GamepadAggregator.java') (Join-Path $PSScriptRoot 'GamepadProtocolTests.java') (Join-Path $PSScriptRoot 'GamepadSenderTests.java') (Join-Path $PSScriptRoot 'GamepadAggregatorTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Gamepad test compilation failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $sourceDirectory 'LeftHandSender.java') (Join-Path $PSScriptRoot 'SharedPhoneLoopback.java')
if ($LASTEXITCODE -ne 0) { throw 'Shared phone loopback compilation failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'GamepadWireHoldTests.java') (Join-Path $PSScriptRoot 'TargetlessSenderTests.java') (Join-Path $PSScriptRoot 'ModeSenderLifecycleTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Sender lifecycle test compilation failed.' }
foreach ($test in @('GamepadProtocolTests', 'GamepadSenderTests', 'GamepadAggregatorTests', 'GamepadWireHoldTests', 'TargetlessSenderTests', 'ModeSenderLifecycleTests')) {
    & $javaPath -cp $outputDirectory ('com.rightpad.capture.' + $test)
    if ($LASTEXITCODE -ne 0) { throw "$test failed." }
}
$deviceTests = Join-Path $androidRoot 'app/src/androidTest/java/com/rightpad/capture'
$lrSources = @('SlideControlLRGesture', 'SlideControlLRDefinition', 'SlideControlLRInstance') | ForEach-Object { Join-Path $deviceTests ($_ + '.java') }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory $lrSources (Join-Path $PSScriptRoot 'ControlConfigTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Control config test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.ControlConfigTests
if ($LASTEXITCODE -ne 0) { throw 'Control config tests failed.' }

& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $sourceDirectory 'ScreenControlFeedback.java') (Join-Path $PSScriptRoot 'ScreenControlFeedbackTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Screen control feedback test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.ScreenControlFeedbackTests
if ($LASTEXITCODE -ne 0) { throw 'Screen control feedback tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'ModePressFeedbackTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Mode PRESS test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.ModePressFeedbackTests $androidRoot (Join-Path $outputDirectory 'mode-press-fixture')
if ($LASTEXITCODE -ne 0) { throw 'Mode PRESS tests failed.' }

& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'SlideControlLRTests.java')
if ($LASTEXITCODE -ne 0) { throw 'LR test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.SlideControlLRTests
if ($LASTEXITCODE -ne 0) { throw 'LR tests failed.' }
& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'SlideControlLRTransportTests.java')
if ($LASTEXITCODE -ne 0) { throw 'LR transport test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.SlideControlLRTransportTests
if ($LASTEXITCODE -ne 0) { throw 'LR transport tests failed.' }

& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $sourceDirectory 'InputHealthStatus.java') (Join-Path $sourceDirectory 'InputHealthTracker.java') (Join-Path $PSScriptRoot 'InputHealthTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Input health test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.InputHealthTests
if ($LASTEXITCODE -ne 0) { throw 'Input health tests failed.' }

& $javacPath --release 17 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'MotionProfileTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Motion profile test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.MotionProfileTests
if ($LASTEXITCODE -ne 0) { throw 'Motion profile tests failed.' }

& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'FixedUnbufferedAcquisitionTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Fixed unbuffered test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.FixedUnbufferedAcquisitionTests $androidRoot
if ($LASTEXITCODE -ne 0) { throw 'Fixed unbuffered tests failed.' }

& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'ReservedControlTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Reserved control test compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.ReservedControlTests $androidRoot
if ($LASTEXITCODE -ne 0) { throw 'Reserved control tests failed.' }

& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $PSScriptRoot 'InputReliabilityTests.java')
if ($LASTEXITCODE -ne 0) { throw 'Input reliability compilation failed.' }
& $javaPath -cp $outputDirectory com.rightpad.capture.InputReliabilityTests
if ($LASTEXITCODE -ne 0) { throw 'Input reliability tests failed.' }

& $javacPath --release 17 -encoding UTF-8 -cp $outputDirectory -d $outputDirectory (Join-Path $peerDirectory 'ProtocolPeer.java')
if ($LASTEXITCODE -ne 0) { throw 'Cross-language protocol peer compilation failed.' }
