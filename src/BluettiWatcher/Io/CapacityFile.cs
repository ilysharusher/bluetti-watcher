using System.Text.Json;

namespace BluettiWatcher.Io;

/// <summary>
/// The battery capacity override saved on the page, <c>capacity.json</c> in the data directory: <c>{"capacityWh":2304}</c>.
/// It wins over config.json's <c>capacityWh</c> and the model table; deleting it returns to them.
/// </summary>
internal static class CapacityFile
{
    public const string FileName = "capacity.json";

    public static string PathOf(string dataDir) => Path.Combine(dataDir, FileName);

    /// <summary>The saved capacity in Wh; null when absent, invalid, out of range, or unreadable (with a log line except when absent).</summary>
    public static int? Read(string dataDir, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(log);
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(PathOf(dataDir)));
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("capacityWh", out var v) && v.ValueKind == JsonValueKind.Number
                && v.TryGetInt32(out int wh))
            {
                if (wh is >= StationCapacities.MinWh and <= StationCapacities.MaxWh) return wh;
                log($"CONFIG - {FileName} holds capacityWh {wh} outside {StationCapacities.MinWh}..{StationCapacities.MaxWh}: ignored");
                return null;
            }
            log($"CONFIG - {FileName} holds no valid integer capacityWh: ignored");
            return null;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            log($"CONFIG - {FileName} is unreadable ({e.GetType().Name}): ignored");
            return null;
        }
    }

    /// <summary>Temp file beside it, then a replace. Throws IOException / UnauthorizedAccessException.</summary>
    public static void Write(string dataDir, int capacityWh) => AtomicJsonFile.Write(PathOf(dataDir), w =>
    {
        w.WriteStartObject();
        w.WriteNumber("capacityWh", capacityWh);
        w.WriteEndObject();
    });

    /// <summary>Removes the override so config.json or the model table applies again. Throws IOException / UnauthorizedAccessException.</summary>
    public static void Delete(string dataDir)
    {
        string path = PathOf(dataDir);
        if (File.Exists(path)) File.Delete(path);
    }
}
