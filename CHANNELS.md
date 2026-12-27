# Building EarTrumpet Channels

Use Windows with the .NET 8 SDK and .NET Framework 4.8. Run these PowerShell commands from the repository root.

```powershell
dotnet build EarTrumpet/Local.csproj -c Release -o Build/Package -p:DebugType=None -p:DebugSymbols=false
```

The x86 executable and its dependencies are in `Build/Package`. Keep the language folders alongside the executable.

## Windows installer

Build the release into a clean folder and include the license, dependency notices and usage instructions in that folder. Use the same files for the portable ZIP and the installer. With Inno Setup 6.7.4 on PATH, run the following from the repository root.

```powershell
ISCC.exe "/DPayload=$PWD\Build\Package" Packaging\Windows\EarTrumpet.iss
```

The installer reads the version from `EarTrumpet.exe` and writes the setup executable to `Build\Installer`. The installer and the Startup page share the current user's `EarTrumpet Channels.lnk` shortcut. Test fresh installation, opt-out, upgrades with startup enabled and disabled, and removal before publishing.

## Channel tests

Use a separate output directory for the test build. At least one Windows playback device must be available.

```powershell
dotnet build EarTrumpet/Local.csproj -c Release -p:ChannelTests=true -o Build/Test
if ($LASTEXITCODE -ne 0) { throw "Test build failed" }
$env:EARTRUMPET_TEST = '1'
try {
    $test = Start-Process .\Build\Test\EarTrumpet.exe -Wait -PassThru
    Get-Content .\Build\Test\checks.txt
    if ($test.ExitCode -ne 0) { throw "Channel tests failed" }
} finally {
    Remove-Item Env:EARTRUMPET_TEST
}
```

The tests exercise mono, stereo, 6, 8, 12 and 16 channels. Simulated sessions cover grouped apps, peak meters, linked sliders and device-wide app reset. Speaker mask checks include side and rear 5.1, 5.1.2 and 7.1.4 layouts. Icon checks cover grouped sessions, native Windows paths and invalid paths.

The startup test toggles the settings checkbox and repairs a moved shortcut in a temporary folder. The device checks enumerate live playback devices and exercise Expand All, Collapse All and the timeout with a shortened delay. They leave live audio levels unchanged. The log contains local device names.
