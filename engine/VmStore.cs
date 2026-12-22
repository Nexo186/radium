// A folder of machine config files: one JSON file per machine.
//
// This is how a user keeps several machines apart. The store only touches
// config files; guest memory and images live elsewhere.

using System.IO;

namespace Radium.Engine;

public sealed class VmStore
{
    public const string FileExtension = ".vm.json";

    public VmStore(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            throw new ArgumentException("folder must not be empty", nameof(folder));
        Folder = Path.GetFullPath(folder);
    }

    public string Folder { get; }

    /// <summary>%APPDATA%\Radium\Machines</summary>
    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Radium", "Machines");

    public string PathFor(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("name must not be empty");

        var safe = new string(name.Trim().Select(c =>
            Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        return Path.Combine(Folder, safe + FileExtension);
    }

    public IReadOnlyList<VmConfig> List()
    {
        if (!Directory.Exists(Folder)) return Array.Empty<VmConfig>();

        var configs = new List<VmConfig>();
        foreach (string file in Directory.EnumerateFiles(Folder, "*" + FileExtension))
        {
            try
            {
                configs.Add(VmConfig.Load(file));
            }
            catch (Exception)
            {
                // A broken file must not hide the other machines.
            }
        }
        return configs.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public VmConfig Create(string name, int memoryMb = 64)
    {
        var config = new VmConfig { Name = name, MemoryMb = memoryMb };
        Save(config);
        return config;
    }

    public VmConfig Load(string name)
    {
        string path = PathFor(name);
        if (!File.Exists(path))
            throw new FileNotFoundException($"machine '{name}' not found: {path}");
        return VmConfig.Load(path);
    }

    public void Save(VmConfig config)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        Directory.CreateDirectory(Folder);
        config.Save(PathFor(config.Name));
    }

    public void Delete(string name)
    {
        string path = PathFor(name);
        if (File.Exists(path)) File.Delete(path);
    }
}
