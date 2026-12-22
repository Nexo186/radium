// Machine configuration for Radium.Engine.
//
// A machine is described by a small JSON file:
//
//   {
//     "name": "Radium Test Machine",
//     "architecture": "x86",
//     "memory_mb": 256,
//     "processors": 1,
//     "backend": "WHP",
//     "boot": { "type": "binary", "path": "boot.bin" },
//     "boot_order": ["binary"]
//   }
//
// `boot_order` and the "disk"/"optical" boot types are reserved now so that a
// future virtual storage device does not change the file format. Only
// "binary" works today.

using System.IO;
using System.Text.Json;

namespace Radium.Engine;

public sealed class BootConfig
{
    /// <summary>"binary" today; "disk" and "optical" are reserved.</summary>
    public string Type { get; set; } = "binary";

    /// <summary>Relative paths are resolved against the config file's folder.</summary>
    public string Path { get; set; } = "";
}

public sealed class VmConfig
{
    public const int MinMemoryMb = 1;
    public const int MaxMemoryMb = 4096;

    /// <summary>Only one virtual processor works today. More is reserved.</summary>
    public const int SupportedProcessors = 1;

    public static readonly string[] KnownBootTypes = { "binary", "disk", "optical" };

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public string Name { get; set; } = "Radium Machine";
    public string Architecture { get; set; } = "x86";
    public int MemoryMb { get; set; } = 64;
    public int Processors { get; set; } = 1;
    public string Backend { get; set; } = "WHP";
    public BootConfig Boot { get; set; } = new();

    /// <summary>Reserved: boot device order, e.g. ["disk", "optical"].</summary>
    public List<string> BootOrder { get; set; } = new() { "binary" };

    /// <summary>Folder used to resolve a relative boot.path. Not part of the JSON.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string SourceDirectory { get; set; } = "";

    public static VmConfig Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("config text is empty");

        VmConfig config;
        try
        {
            config = JsonSerializer.Deserialize<VmConfig>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("config is not valid JSON: " + ex.Message);
        }

        if (config is null) throw new InvalidOperationException("config is not a JSON object");
        config.Boot ??= new BootConfig();
        config.BootOrder ??= new List<string>();
        config.Validate();
        return config;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static VmConfig Load(string path)
    {
        string full = Path.GetFullPath(path);
        VmConfig config = Parse(File.ReadAllText(full));
        config.SourceDirectory = Path.GetDirectoryName(full) ?? "";
        return config;
    }

    public void Save(string path)
    {
        Validate();
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full) ?? ".");
        File.WriteAllText(full, ToJson());
        SourceDirectory = Path.GetDirectoryName(full) ?? "";
    }

    /// <summary>Absolute path to the boot image. Relative paths use the config folder.</summary>
    public string ResolveBootPath()
    {
        string raw = (Boot?.Path ?? "").Trim();
        if (raw.Length == 0) return "";
        if (Path.IsPathRooted(raw)) return Path.GetFullPath(raw);
        string baseDir = SourceDirectory.Length == 0 ? Directory.GetCurrentDirectory() : SourceDirectory;
        return Path.GetFullPath(Path.Combine(baseDir, raw));
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
            throw new InvalidOperationException("name must not be empty");

        string name = Name.Trim();
        if (name.Length > 64)
            throw new InvalidOperationException($"name must be 64 characters or fewer (got {name.Length})");
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("name must not contain characters that a file name cannot hold");

        if (!string.Equals(Architecture, "x86", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"architecture '{Architecture}' is not supported. Supported: x86");

        if (MemoryMb < MinMemoryMb || MemoryMb > MaxMemoryMb)
            throw new InvalidOperationException(
                $"memory_mb must be {MinMemoryMb}..{MaxMemoryMb} (got {MemoryMb})");

        if (Processors != SupportedProcessors)
            throw new InvalidOperationException(
                $"processors must be {SupportedProcessors} today (got {Processors}). " +
                "Multiple processors are reserved, not implemented.");

        if (!string.Equals(Backend, "WHP", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"backend '{Backend}' is not supported. Supported: WHP");

        if (Boot is null)
            throw new InvalidOperationException("boot section is missing");

        string type = (Boot.Type ?? "").Trim().ToLowerInvariant();
        if (Array.IndexOf(KnownBootTypes, type) < 0)
            throw new InvalidOperationException(
                $"boot.type '{Boot.Type}' is unknown. Known: {string.Join(", ", KnownBootTypes)}");

        if (BootOrder is null || BootOrder.Count == 0)
            throw new InvalidOperationException("boot_order must list at least one device");

        foreach (string device in BootOrder)
        {
            string d = (device ?? "").Trim().ToLowerInvariant();
            if (Array.IndexOf(KnownBootTypes, d) < 0)
                throw new InvalidOperationException(
                    $"boot_order entry '{device}' is unknown. Known: {string.Join(", ", KnownBootTypes)}");
        }
    }
}
