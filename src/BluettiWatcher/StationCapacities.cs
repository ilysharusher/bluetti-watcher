namespace BluettiWatcher;

/// <summary>Nominal built-in battery capacities (Wh) for BLUETTI models whose capacity is fixed.</summary>
internal static class StationCapacities
{
    /// <summary>Smallest accepted battery capacity override, Wh.</summary>
    public const int MinWh = 50;

    /// <summary>Largest accepted battery capacity override, Wh.</summary>
    public const int MaxWh = 100_000;

    private static readonly Dictionary<string, int> ByModel = new(StringComparer.OrdinalIgnoreCase)
    {
        // IoT V1 built-in battery models
        ["AC200L"] = 2048,
        ["AC200M"] = 2048,
        ["AC200PL"] = 2304,
        ["EB3A"] = 268,
        ["EP500"] = 5100,
        ["EP500P"] = 5120,
        // IoT V2 built-in battery models
        ["AC2A"] = 205,
        ["AC2P"] = 230,
        ["AC50B"] = 448,
        ["AC60"] = 403,
        ["AC60P"] = 504,
        ["AC70"] = 768,
        ["AC70P"] = 864,
        ["AC180"] = 1152,
        ["AC180P"] = 1440,
        ["AC180T"] = 1434,
        ["AP300"] = 2765,
        ["EL10"] = 128,
        ["EL30V2"] = 288,
        ["EL100V2"] = 1024,
        ["Handsfree 1"] = 269,
        ["PR30V2"] = 320,
        ["PR100V2"] = 1024,
        // Modular head units (AC300, AC500, EP600, EP760, EP800, EP2000) have no fixed built-in battery and return null.
    };

    /// <summary>Nominal battery capacity in Wh for <paramref name="model"/>, or null when blank, modular, or unknown.</summary>
    public static int? For(string? model) =>
        string.IsNullOrWhiteSpace(model) ? null : ByModel.TryGetValue(model, out int wh) ? wh : null;
}
