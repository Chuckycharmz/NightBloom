# NightBloom 2.0.0 — Quick guide

NightBloom (formerly HDR Game Switcher) controls the Windows global HDR setting for each monitor and can turn it on or off automatically when a configured game starts.

The app does not change a game’s own in-game HDR setting.

## Getting started

1. Extract the whole ZIP file to a folder of your choice.
2. Optionally, verify the checksums in `SHA256SUMS.txt`.
3. Run `NightBloom.exe`.
4. Turn HDR on for a display from the **Displays** page, or add a game from the **Games** page (button, or drag and drop an `.exe` onto the window).

No .NET installation and no Internet access are required. The app does not normally ask for administrator rights.

The interface is in English by default; French is available in **Settings → Interface → Language**.

A brief black screen or flicker is normal while HDR switches.

## Shortcut and notification area

- default shortcut: `Ctrl + Shift + H`;
- double-click the notification icon: open the window;
- right-click the icon: quickly turn HDR on, off, or toggle it;
- use **Quit** in that menu to stop monitoring cleanly and perform any pending restore.

## Files and privacy

Settings and profiles are saved in:

```text
%LocalAppData%\NightBloom\settings.json
```

Settings from a previous HDR Game Switcher installation are imported automatically on first launch.

Logs are saved in:

```text
%LocalAppData%\NightBloom\Logs\
```

## Diagnostics

From PowerShell:

```powershell
.\NightBloom.exe --diagnostic
```

This command reads the Windows version and monitor state without changing HDR.

## Unsigned release

This release is not digitally signed, so Windows SmartScreen may show a reputation warning on first launch. Only run the file if it comes from a trusted source, and verify its SHA-256 checksum. No self-signed or untrusted certificate has been added to the executable.

See `COMPATIBILITY.txt` for requirements and known limitations.
