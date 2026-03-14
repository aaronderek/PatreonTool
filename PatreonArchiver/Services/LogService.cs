using System.Text;

namespace PatreonArchiver.Services;

/// <summary>
/// Simple in-memory + file log that UI can display.
/// Thread-safe. Newest entries at the end.
/// Also writes to a log file for reliability.
/// </summary>
public sealed class LogService
{
    private readonly List<string> _lines = [];
    private readonly object _lock = new();
    private readonly string _logFilePath;
    private readonly StreamWriter _writer;

    public LogService()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PatreonArchiver");
        Directory.CreateDirectory(dir);
        _logFilePath = Path.Combine(dir, "log.txt");

        // Start fresh each launch; use a StreamWriter for thread-safe appending
        _writer = new StreamWriter(_logFilePath, append: false, encoding: Encoding.UTF8)
        {
            AutoFlush = true
        };
        _writer.WriteLine($"=== PatreonArchiver started {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
    }

    public void Log(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        lock (_lock)
        {
            _lines.Add(line);
            try { _writer.WriteLine(line); } catch { }
        }
    }

    public void Log(string category, string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] [{category}] {message}";
        lock (_lock)
        {
            _lines.Add(line);
            try { _writer.WriteLine(line); } catch { }
        }
    }

    public string GetAll()
    {
        lock (_lock)
        {
            return string.Join(Environment.NewLine, _lines);
        }
    }

    public string LogFilePath => _logFilePath;

    public void Clear()
    {
        lock (_lock)
        {
            _lines.Clear();
        }
    }
}
