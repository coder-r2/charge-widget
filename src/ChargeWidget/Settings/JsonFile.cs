using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ChargeWidget.Core;

namespace ChargeWidget.Settings;

/// <summary>Crash-proof JSON file access (SPEC §7.1): atomic writes; a bad file becomes <c>*.bak</c> and defaults apply.</summary>
internal static class JsonFile
{
    public static T Load<T>(string path, JsonTypeInfo<T> type)
        where T : class, new()
    {
        if (!File.Exists(path)) return new T();
        try
        {
            // ReadAllText rather than bytes: it tolerates the BOM some editors add.
            return JsonSerializer.Deserialize(File.ReadAllText(path), type) ?? throw new JsonException("The file contains only 'null'.");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Cannot read {path}; using defaults and keeping the file as .bak", ex);
            Quarantine(path);
            return new T();
        }
    }

    /// <summary>Writes to a temporary file and swaps it in, so a crash never leaves a half-written file.</summary>
    public static bool Save<T>(string path, T value, JsonTypeInfo<T> type)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, value, type);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Cannot save {path}", ex);
            return false;
        }
    }

    private static void Quarantine(string path)
    {
        try
        {
            File.Move(path, path + ".bak", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Cannot rename {path} to .bak", ex);
        }
    }
}
