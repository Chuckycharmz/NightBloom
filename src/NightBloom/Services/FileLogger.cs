using System.Text;

namespace NightBloom.Services;

public sealed class FileLogger : IAppLogger
{
    private readonly object _gate = new();
    private readonly string _logFile;

    public FileLogger(string? baseDirectory = null)
    {
        var root = baseDirectory ?? AppPaths.DataRoot;
        LogDirectory = Path.Combine(root, "Logs");
        Directory.CreateDirectory(LogDirectory);
        _logFile = Path.Combine(LogDirectory, $"{AppPaths.ProductName}-{DateTime.Now:yyyy-MM-dd}.log");
    }

    public string LogDirectory { get; }
    public void Info(string message) => Write("INFO", message, null);
    public void LogError(string message, Exception? exception = null) => Write("ERREUR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        var line = $"{DateTimeOffset.Now:O} [{level}] {Sanitize(message)}";
        if (exception is not null) line += $" | {exception.GetType().Name}: {Sanitize(exception.Message)}";
        lock (_gate)
        {
            File.AppendAllText(_logFile, line + Environment.NewLine, new UTF8Encoding(false));
        }
    }

    private static string Sanitize(string value) => value.Replace('\r', ' ').Replace('\n', ' ');
}
