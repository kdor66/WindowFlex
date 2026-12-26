using System.Globalization;
using System.Text;
using System.Threading.Channels;
using WindowFlex.Core;

namespace WindowFlex.Settings;

/// <summary>Non-blocking log: callers only enqueue, so logging can never stall input handling.</summary>
public sealed class FileLog : IAppLog, IDisposable
{
    private const long MaxBytes = 1_000_000;
    private const int MaxQueuedLines = 2_000;

    private readonly Channel<string> _lines = Channel.CreateBounded<string>(
        new BoundedChannelOptions(MaxQueuedLines) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly string _path;
    private readonly Task _writer;

    public bool InfoEnabled { get; set; }

    public FileLog(string directory)
    {
        _path = Path.Combine(directory, "windowflex.log");
        _writer = Task.Run(() => WriteLoopAsync(directory));
    }

    public void Info(string message)
    {
        if (InfoEnabled)
            Enqueue("INFO", message);
    }

    public void Warn(string message) => Enqueue("WARN", message);

    public void Error(string message, Exception? ex = null) =>
        Enqueue("ERROR", ex is null ? message : message + Environment.NewLine + ex);

    private void Enqueue(string level, string message) =>
        _lines.Writer.TryWrite($"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} {level} {message}");

    private async Task WriteLoopAsync(string directory)
    {
        await foreach (var line in _lines.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                Directory.CreateDirectory(directory);
                if (File.Exists(_path) && new FileInfo(_path).Length > MaxBytes)
                    File.Move(_path, _path + ".1", overwrite: true);
                File.AppendAllText(_path, line + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A failing log must never affect the application.
            }
        }
    }

    public void Dispose()
    {
        _lines.Writer.TryComplete();
        _writer.Wait(TimeSpan.FromSeconds(2));
    }
}
