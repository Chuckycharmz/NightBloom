using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "WPF owns the App lifetime; resources are disposed during graceful shutdown and session ending.", Scope = "type", Target = "~T:NightBloom.App")]
[assembly: SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "WPF owns the Window lifetime; the hotkey is released by Closing and application shutdown.", Scope = "type", Target = "~T:NightBloom.MainWindow")]
[assembly: SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The semaphore has application lifetime and is not disposed while asynchronous profile events can still arrive.", Scope = "type", Target = "~T:NightBloom.Services.ProfileExecutionCoordinator")]
[assembly: SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Instance properties are required for WPF data binding.", Scope = "member", Target = "~P:NightBloom.MainWindow.VersionText")]
[assembly: SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Instance properties are required for WPF data binding.", Scope = "member", Target = "~P:NightBloom.MainWindow.Languages")]
