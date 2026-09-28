# NightBloom

NightBloom (formerly HDR Game Switcher) is a lightweight Windows 11 app that reads and changes the Windows global HDR setting, monitor by monitor, and can automatically apply an HDR policy when a configured game starts. It is written in C#/.NET 8 with WPF and needs neither an Internet connection at runtime nor administrator rights in normal use.

> The app controls the Windows-managed HDR state for the selected display. It does not control the HDR option of a game’s engine or graphics menu.

## Features

- detection of active monitors and of the primary display;
- HDR state and capability read through the Windows CCD APIs;
- per-monitor turn on, turn off and toggle;
- `.exe` profiles with an action at launch and restore on exit;
- deterministic arbitration between several games running at once;
- configurable global shortcut (`Ctrl+Shift+H` by default);
- notification-area icon with quick commands;
- automatic startup in the current user’s context;
- atomic JSON configuration and local logs;
- command-line diagnostics;
- self-contained single-file `win-x64` executable;
- English and French interface (English by default), switchable live in Settings.

### Interface

- side navigation (Displays, Games, Settings) and shortcuts `Ctrl+1` to `Ctrl+3`, `F5`, `Ctrl+N`;
- overview: active displays, HDR on, watched games and game currently running;
- display cards numbered like “Identify”, with one-click choice of the shortcut display;
- game cards with the executable’s real icon, and direct pause, edit and delete;
- add a game by dragging and dropping an `.exe` onto the window;
- HDR state automatically re-read when returning to the window and after a Windows display change;
- [Lucide](https://lucide.dev) icons, regenerated with `scripts\generate-lucide-icons.ps1`;
- NightBloom palette: Carbon Black, Charcoal Brown, Silver, Floral White and Spicy Paprika.

A brief black screen or flicker is normal while HDR switches.

## Screenshots

Screenshots to add after visual validation on the target physical displays:

- dashboard with several displays;
- profile editor;
- notification-area menu;
- Settings page.

## Development prerequisites

- Windows 11 64-bit;
- .NET 8 SDK x64 (`dotnet --list-sdks` must list an `8.0.x` version);
- PowerShell 5.1 or later.

The Windows SDK is not required to compile the existing P/Invoke declarations, but its `wingdi.h` file is the reference to check the structures against when updating them. The modern HDR structures match the Windows 11 24H2 SDK or later.

If the .NET 8 SDK is missing, install it officially with WinGet:

```powershell
winget install Microsoft.DotNet.SDK.8
```

## Structure

```text
NightBloom.sln
├── src/NightBloom/
│   ├── Interop/                 Win32 CCD declarations
│   ├── Localization/            English and French strings, Loc helper
│   ├── Models/                  monitors, profiles and settings
│   ├── Services/                HDR, display, processes, persistence, tray, shortcut
│   ├── Themes/                  theme, generated Lucide icons (Icons.xaml)
│   ├── App.xaml(.cs)            NightBloom palette, styles, composition and lifecycle
│   ├── MainWindow.xaml(.cs)     main interface
│   ├── ConfirmDialog.xaml(.cs)  confirmations in the app’s style
│   └── ProfileDialog.xaml(.cs)  profile editor
├── tests/NightBloom.Tests/      test runner with no external dependency
├── scripts/build.ps1            build, tests and publish
├── scripts/generate-icon.ps1    NightBloom.ico from Assets/NightBloom_v2.png
├── scripts/generate-lucide-icons.ps1  Themes/Icons.xaml from Lucide
└── artifacts/publish/win-x64/   published output (generated)
```

## Build and test

From the repository root:

```powershell
dotnet build NightBloom.sln -c Debug
dotnet run --project tests/NightBloom.Tests/NightBloom.Tests.csproj -c Debug --no-restore
```

The test project is a self-contained unit test runner, so no NuGet test framework is added to the software. It returns exit code `0` when all tests pass and only uses HDR test doubles: it never changes the machine’s real HDR state.

The full pipeline can be run with:

```powershell
.\scripts\build.ps1
```

It also creates the verified portable package `artifacts\package\NightBloom-v2.0.0-win-x64.zip`.

## Self-contained publish

Exact command:

```powershell
dotnet publish src/NightBloom/NightBloom.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=true -o artifacts/publish/win-x64
```

The final executable is `artifacts/publish/win-x64/NightBloom.exe`. It can be copied and run without a separate .NET installation.

### Portable package

The distributable package can also be produced on its own with:

```powershell
.\scripts\package-portable.ps1 -Version 2.0.0
```

This standalone command publishes the executable to `artifacts\publish\v2.0.0\win-x64`. The ZIP contains only `NightBloom.exe`, `README-user.md`, `COMPATIBILITY.txt` and `SHA256SUMS.txt`. The script then extracts the ZIP to a temporary folder, checks its file list, rejects development file extensions, verifies every SHA-256 checksum and runs the diagnostics from the extracted copy. The temporary folder is deleted after verification.

Release 2.0.0 is deliberately **unsigned**. No self-signed, test or untrusted certificate is used, so a SmartScreen warning is possible until a reputation or a trusted signature is available.

## HDR APIs and compatibility

The app enumerates active paths with `GetDisplayConfigBufferSizes` and `QueryDisplayConfig`, then gets names with `DisplayConfigGetDeviceInfo`.

- Windows 11 24H2 (build 26100) and later: `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2` and `DISPLAYCONFIG_SET_HDR_STATE`; the HDR and WCG flags are therefore separate.
- Earlier Windows 11: falls back to `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO` and `DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE`.

Every write is followed by several reads back from Windows. An operation is reported as successful only when the state read back matches the request. The critical P/Invoke structure sizes are also validated at startup.

### Diagnostics

In PowerShell or the command prompt:

```powershell
.\artifacts\publish\win-x64\NightBloom.exe --diagnostic
```

The diagnostics show the actual Windows version, the selected API, and the name, ID, capability and HDR state of each active display. They change no setting.

## Game profiles

A profile stores the executable’s absolute path, the target monitor, the launch action, the restore option and whether it is enabled. Monitoring takes a snapshot of processes at the configured interval (3 seconds by default) and does not keep rewriting the same state.

The full path is compared when it is readable. If Windows denies reading the path, a name match is accepted only when a single active profile uses that executable name; the status then becomes “Inaccessible” and the fallback is logged. This rule reduces false positives.

### Simultaneous games

The rule, applied separately for each monitor:

1. the real state is remembered when the first profile starts;
2. the most recently started profile whose action is not “Leave unchanged” takes priority;
3. when it closes, the most recent explicit profile still running takes priority again;
4. no previous state is restored while another profile is still running;
5. after the last profile closes, the initial state is restored if at least one profile of that session asked for a restore.

A manual change made during an active game session is accepted and is not constantly undone. It may however be replaced at the next profile start/stop, and the state remembered before the first game remains the final restore target.

## Settings and logs

- settings: `%LocalAppData%\NightBloom\settings.json`;
- logs: `%LocalAppData%\NightBloom\Logs\`.

On first launch, settings and profiles from the former `%LocalAppData%\HDRGameSwitcher` folder are imported automatically, together with the start-with-Windows entry.

Settings are written to a temporary file in the same folder, flushed to disk and then atomically replaced. Logs include starts, shutdowns, displays, HDR calls, Win32 codes, processes, restores and exceptions. Full game paths are not copied into the logs.

Automatic startup only uses `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, then reads the value back to confirm the result. No administrator privilege is requested.

## Known limitations

- On Windows 11 before 24H2, the legacy API exposes “advanced color” and may confuse a WCG-only display with an HDR display; the interface shows the result available through that legacy API.
- A Remote Desktop session generally gives no access to physical HDR control. The app says so explicitly and refuses to toggle.
- The graphics driver and the display must expose the CCD APIs correctly. A Win32 code is logged otherwise.
- A very short-lived game that starts and exits between two detection intervals may be missed.
- The target display must stay connected. If it disappears, the restore is logged as impossible rather than redirected to another display.
- The app does not enable per-app Auto HDR, a game’s own HDR, or any NVIDIA/AMD API.

## Troubleshooting

1. Run the `--diagnostic` command and check the Windows build and the selected API.
2. In **Windows Settings > System > Display > HDR**, check that the monitor reports HDR support.
3. Leave any Remote Desktop session and test in the machine’s local session.
4. Update the graphics driver from its vendor if `DisplayConfigGetDeviceInfo` returns an error.
5. Open the logs from the Settings page and note the exact Win32 code.
6. If the shortcut is unavailable, pick another one: another app has probably registered it.
7. If a profile shows “Not found”, select its `.exe` again. If it shows “Inaccessible”, avoid having several profiles that share the same file name.

## Recommended hardware validation

To run locally on a Windows 11 PC connected to at least one HDR display:

1. Open **Windows Settings > System > Display > HDR** for the test monitor and note the initial state.
2. Run `NightBloom.exe --diagnostic` and confirm the reported name, ID, capability and state.
3. Start the app normally, click **Turn HDR on**, accept the brief black screen, then check that Windows shows HDR on.
4. Turn it off, then check the Windows state and the value read back in the app.
5. Test toggling with `Ctrl+Shift+H`, then from the notification-area menu.
6. Add a test executable as a profile, choose the action opposite to the current state and enable restore.
7. Start the executable, wait at most the configured interval and check the HDR change; close it and check the restore.
8. Repeat with two executables and opposite actions to confirm that the last one started wins and that the first one takes priority again when the second closes.
9. Close the app with a profile running via **Quit** in the notification area and confirm the restore.
10. Finally test a secondary monitor, then an unplug/replug, checking the logs.

## Windows references

- [DisplayConfigGetDeviceInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-displayconfiggetdeviceinfo)
- [DisplayConfigSetDeviceInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-displayconfigsetdeviceinfo)
- [DISPLAYCONFIG_DEVICE_INFO_TYPE](https://learn.microsoft.com/windows/win32/api/wingdi/ne-wingdi-displayconfig_device_info_type)
- [QueryDisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-querydisplayconfig)

## License

Project code shipped with no third-party runtime dependency. Icons come from [Lucide](https://lucide.dev) (ISC license). Add the desired distribution license before a public release.
