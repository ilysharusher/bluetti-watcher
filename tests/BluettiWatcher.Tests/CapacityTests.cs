using System.Text.Json;
using BluettiWatcher.Io;

namespace BluettiWatcher.Tests;

public sealed class CapacityTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bluetti-watcher-cap-" + Guid.NewGuid().ToString("N"));

    public CapacityTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    // ---- StationCapacities

    [Theory]
    // V1
    [InlineData("AC200L", 2048)]
    [InlineData("AC200M", 2048)]
    [InlineData("AC200PL", 2304)]
    [InlineData("EB3A", 268)]
    [InlineData("EP500", 5100)]
    [InlineData("EP500P", 5120)]
    // V2
    [InlineData("AC2A", 205)]
    [InlineData("AC2P", 230)]
    [InlineData("AC50B", 448)]
    [InlineData("AC60", 403)]
    [InlineData("AC60P", 504)]
    [InlineData("AC70", 768)]
    [InlineData("AC70P", 864)]
    [InlineData("AC180", 1152)]
    [InlineData("AC180P", 1440)]
    [InlineData("AC180T", 1434)]
    [InlineData("AP300", 2765)]
    [InlineData("EL10", 128)]
    [InlineData("EL30V2", 288)]
    [InlineData("EL100V2", 1024)]
    [InlineData("Handsfree 1", 269)]
    [InlineData("PR30V2", 320)]
    [InlineData("PR100V2", 1024)]
    public void For_returns_exact_nominal_wh_for_all_23_built_in_models(string model, int expectedWh)
    {
        ArgumentNullException.ThrowIfNull(model);
        Assert.Equal(expectedWh, StationCapacities.For(model));
        string lower = new([.. model.Select(char.ToLowerInvariant)]);
        Assert.Equal(expectedWh, StationCapacities.For(lower));
        Assert.Equal(expectedWh, StationCapacities.For(model.ToUpperInvariant()));
    }

    [Theory]
    [InlineData("AC300")]
    [InlineData("AC500")]
    [InlineData("EP600")]
    [InlineData("EP760")]
    [InlineData("EP800")]
    [InlineData("EP2000")]
    [InlineData("ac300")]
    [InlineData("UNKNOWN")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void For_returns_null_for_modular_unknown_or_blank_models(string? model) =>
        Assert.Null(StationCapacities.For(model));

    [Fact]
    public void Bounds_are_50_and_100000()
    {
        Assert.Equal(50, StationCapacities.MinWh);
        Assert.Equal(100_000, StationCapacities.MaxWh);
    }

    // ---- CapacityFile

    [Fact]
    public void Read_missing_file_or_directory_returns_null_without_logging()
    {
        var logs = new List<string>();
        Assert.Null(CapacityFile.Read(_dir, logs.Add));
        Assert.Null(CapacityFile.Read(Path.Combine(_dir, "does-not-exist"), logs.Add));
        Assert.Empty(logs);
    }

    [Fact]
    public void Write_read_and_delete_round_trip()
    {
        var logs = new List<string>();
        CapacityFile.Write(_dir, 1440);
        Assert.Equal("""{"capacityWh":1440}""", File.ReadAllText(CapacityFile.PathOf(_dir)));
        Assert.False(File.Exists(CapacityFile.PathOf(_dir) + ".tmp"));
        Assert.Equal(1440, CapacityFile.Read(_dir, logs.Add));
        Assert.Empty(logs);

        CapacityFile.Delete(_dir);
        Assert.False(File.Exists(CapacityFile.PathOf(_dir)));
        CapacityFile.Delete(_dir);   // missing: no-op
        Assert.Null(CapacityFile.Read(_dir, logs.Add));
        Assert.Empty(logs);
    }

    [Theory]
    [InlineData(50)]
    [InlineData(100_000)]
    public void Read_accepts_min_and_max_bounds(int wh)
    {
        var logs = new List<string>();
        File.WriteAllText(CapacityFile.PathOf(_dir), $"{{\"capacityWh\":{wh}}}");
        Assert.Equal(wh, CapacityFile.Read(_dir, logs.Add));
        Assert.Empty(logs);
    }

    [Theory]
    [InlineData("{\"capacityWh\":49}")]
    [InlineData("{\"capacityWh\":0}")]
    [InlineData("{\"capacityWh\":-100}")]
    [InlineData("{\"capacityWh\":100001}")]
    [InlineData("{\"capacityWh\":1000.5}")]
    [InlineData("{\"capacityWh\":\"1000\"}")]
    [InlineData("{\"capacityWh\":null}")]
    [InlineData("{}")]
    [InlineData("[1000]")]
    [InlineData("{bad json")]
    public void Read_rejects_invalid_or_out_of_range_content_and_logs(string json)
    {
        var logs = new List<string>();
        File.WriteAllText(CapacityFile.PathOf(_dir), json);
        Assert.Null(CapacityFile.Read(_dir, logs.Add));
        var msg = Assert.Single(logs);
        Assert.StartsWith("CONFIG - capacity.json", msg, StringComparison.Ordinal);
    }

    // ---- StationConfig resolution

    private static StationConfig Deserialize(string json) =>
        JsonSerializer.Deserialize(json, StationJson.Default.StationConfig)!;

    [Fact]
    public void Default_config_resolves_from_model_table()
    {
        var cfg = new StationConfig();
        Assert.Null(cfg.CapacityWh);
        Assert.False(cfg.CapacityWhSet);
        Assert.Equal(2304, cfg.ModelCapacityWh);
        Assert.Equal(2304, cfg.EffectiveCapacityWh);
        Assert.Equal("model", cfg.CapacitySource);
    }

    [Fact]
    public void Omitted_or_null_capacityWh_in_json_falls_back_to_model()
    {
        var ac180 = Deserialize("""{"type":"AC180"}""");
        Assert.False(ac180.CapacityWhSet);
        Assert.Equal(1152, ac180.EffectiveCapacityWh);
        Assert.Equal("model", ac180.CapacitySource);

        var explicitNull = Deserialize("""{"type":"AC70","capacityWh":null}""");
        Assert.False(explicitNull.CapacityWhSet);
        Assert.Equal(768, explicitNull.EffectiveCapacityWh);
        Assert.Equal("model", explicitNull.CapacitySource);

        var modular = Deserialize("""{"type":"AC300"}""");
        Assert.Null(modular.ModelCapacityWh);
        Assert.Null(modular.EffectiveCapacityWh);
        Assert.Equal("unknown", modular.CapacitySource);
    }

    [Fact]
    public void Positive_config_capacityWh_overrides_model()
    {
        var cfg = Deserialize("""{"type":"AC180","capacityWh":2000}""");
        Assert.True(cfg.CapacityWhSet);
        Assert.Equal(1152, cfg.ModelCapacityWh);
        Assert.Equal(2000, cfg.EffectiveCapacityWh);
        Assert.Equal("config", cfg.CapacitySource);
    }

    [Theory]
    [InlineData("""{"type":"AC200PL","capacityWh":0}""", 0)]
    [InlineData("""{"type":"AC200PL","capacityWh":-100}""", -100)]
    public void Non_positive_explicit_capacityWh_does_not_fall_back_to_model(string json, int raw)
    {
        var cfg = Deserialize(json);
        Assert.True(cfg.CapacityWhSet);
        Assert.Equal(raw, cfg.CapacityWh);
        Assert.Equal(2304, cfg.ModelCapacityWh);
        Assert.Null(cfg.EffectiveCapacityWh);
        Assert.Equal("unknown", cfg.CapacitySource);
    }

    [Fact]
    public void PageCapacityWh_overrides_config_invalid_config_and_model()
    {
        var cfg = Deserialize("""{"type":"AC200PL","capacityWh":0}""");
        cfg.PageCapacityWh = 3072;
        Assert.Equal(3072, cfg.EffectiveCapacityWh);
        Assert.Equal("page", cfg.CapacitySource);

        cfg.PageCapacityWh = null;
        Assert.Null(cfg.EffectiveCapacityWh);
        Assert.Equal("unknown", cfg.CapacitySource);

        var cfg2 = Deserialize("""{"type":"AC180","capacityWh":1500}""");
        cfg2.PageCapacityWh = 2304;
        Assert.Equal(2304, cfg2.EffectiveCapacityWh);
        Assert.Equal("page", cfg2.CapacitySource);

        cfg2.PageCapacityWh = 0;   // cleared
        Assert.Equal(1500, cfg2.EffectiveCapacityWh);
        Assert.Equal("config", cfg2.CapacitySource);
    }

    [Fact]
    public void PageStation_changes_model_capacity_when_no_override_is_set()
    {
        var cfg = new StationConfig();
        cfg.PageStation = new StationIdentity("AA:BB:CC:DD:EE:FF", "AC70P");
        Assert.Equal(864, cfg.ModelCapacityWh);
        Assert.Equal(864, cfg.EffectiveCapacityWh);
        Assert.Equal("model", cfg.CapacitySource);

        cfg.PageStation = new StationIdentity("AA:BB:CC:DD:EE:FF", "AC500");
        Assert.Null(cfg.ModelCapacityWh);
        Assert.Null(cfg.EffectiveCapacityWh);
        Assert.Equal("unknown", cfg.CapacitySource);
    }
}
