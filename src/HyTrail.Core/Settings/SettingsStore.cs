using System.Text.Json;
using System.Text.Json.Serialization;

namespace HyTrail.Core.Settings;

/// <summary>
/// Holds the current settings snapshot, raises Changed, and saves to
/// %AppData%\HyTrail\settings.json (debounced).
/// </summary>
public sealed class SettingsStore : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _gate = new();
    private readonly string _path;
    private readonly Timer _saveTimer;
    private TrailSettings _current;

    public SettingsStore(string? path = null)
    {
        _path = path ?? DefaultPath;
        _current = Load(_path);
        _saveTimer = new Timer(_ => SaveNow(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HyTrail", "settings.json");

    public TrailSettings Current => Volatile.Read(ref _current);

    /// <summary>Raised on the thread that called Update.</summary>
    public event Action<TrailSettings>? Changed;

    public void Update(Func<TrailSettings, TrailSettings> change)
    {
        TrailSettings next;
        lock (_gate)
        {
            next = change(_current).Sanitized();
            if (ReferenceEquals(next, _current) || next == _current) return;
            Volatile.Write(ref _current, next);
        }
        Changed?.Invoke(next);
        _saveTimer.Change(500, Timeout.Infinite);
    }

    public void SaveNow()
    {
        try
        {
            var dir = Path.GetDirectoryName(_path)!;
            Directory.CreateDirectory(dir);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Current, JsonOptions));
            File.Move(tmp, _path, overwrite: true);
        }
        catch
        {
            // Saving settings is best-effort; never crash the app over it.
        }
    }

    private static TrailSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<TrailSettings>(File.ReadAllText(path), JsonOptions);
                if (loaded != null) return loaded.Sanitized();
            }
        }
        catch
        {
            // Corrupt file: fall back to defaults.
        }
        return new TrailSettings();
    }

    public void Dispose()
    {
        _saveTimer.Dispose();
        SaveNow();
    }
}
