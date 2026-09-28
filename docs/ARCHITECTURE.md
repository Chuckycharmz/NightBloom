# Architecture

The WPF interface contains no Win32 logic and no profile rules. Dependencies are composed in `App.xaml.cs` without an external container.

```text
MainWindow / Tray / Hotkey
          │
          ├── IDisplayService ── QueryDisplayConfig + target names
          ├── IHdrService ────── DisplayConfigGet/SetDeviceInfo
          ├── ISettingsService ─ atomic JSON
          └── IStartupService ── per-user Run key

GameProcessMonitor ─ start/stop events ─> ProfileExecutionCoordinator
                                           ├── IDisplayService
                                           └── IHdrService
```

`ProfileExecutionCoordinator` serializes transitions with a semaphore. For each monitor ID it keeps the initial state and the logical stack of active profiles. This class has no WPF dependency and is tested with test doubles.

The process monitor only raises an event on a stopped→running or running→stopped transition. Several processes matching the same executable are therefore treated as a single game session.

User-facing text lives in `Localization/Strings.en.xaml` and `Localization/Strings.fr.xaml`. XAML uses `DynamicResource`, so switching language in Settings updates the interface without a restart; code reads the same strings through `Loc.T` / `Loc.F`.
