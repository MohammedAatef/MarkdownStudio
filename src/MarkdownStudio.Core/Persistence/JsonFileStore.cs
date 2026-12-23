using System.Text.Json;
using System.Text.Json.Serialization;

namespace MarkdownStudio.Core.Persistence;

/// <summary>
/// Loads/saves a settings object as JSON. Writes are atomic (temp file + move) and a corrupt file is
/// backed up and replaced by defaults instead of crashing the application.
/// </summary>
public sealed class JsonFileStore<T> where T : class, new()
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Action<Exception, string>? _onError;

    public JsonFileStore(string filePath, Action<Exception, string>? onError = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path must not be empty.", nameof(filePath));
        }

        FilePath = filePath;
        _onError = onError;
    }

    public string FilePath { get; }

    public T Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new T();
            }

            string json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<T>(json, Options) ?? new T();
        }
        catch (JsonException ex)
        {
            _onError?.Invoke(ex, $"Corrupt JSON in '{FilePath}', falling back to defaults.");
            TryBackupCorruptFile();
            return new T();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _onError?.Invoke(ex, $"Could not read '{FilePath}'.");
            return new T();
        }
    }

    public bool Save(T value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        string temp = FilePath + ".tmp";
        try
        {
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
            File.Move(temp, FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _onError?.Invoke(ex, $"Could not write '{FilePath}'.");
            return false;
        }
    }

    private void TryBackupCorruptFile()
    {
        try
        {
            File.Copy(FilePath, FilePath + ".bad", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _onError?.Invoke(ex, $"Could not back up corrupt file '{FilePath}'.");
        }
    }
}
