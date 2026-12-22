// Where the boot image comes from.
//
// The machine does not load files itself. It asks an IBootSource for the image
// bytes. Today only a raw binary file is supported. A future virtual disk or
// optical device adds another IBootSource (and its own device emulation) instead
// of changing VirtualMachine.

using System.IO;

namespace Radium.Engine;

public interface IBootSource
{
    /// <summary>"binary", "disk", "optical" or "memory".</summary>
    string Kind { get; }

    /// <summary>Short text for logs and the manager window.</summary>
    string Description { get; }

    byte[] ReadImage();
}

public sealed class BinaryBootSource : IBootSource
{
    private readonly string _path;

    public BinaryBootSource(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException("boot.path is empty; set a boot image for this machine");
        _path = Path.GetFullPath(path);
    }

    public string Kind => "binary";
    public string Description => _path;

    public byte[] ReadImage()
    {
        if (!File.Exists(_path))
            throw new FileNotFoundException("boot image not found: " + _path);
        return File.ReadAllBytes(_path);
    }
}

/// <summary>An image already in host memory, for tests and the tiny guest.</summary>
public sealed class MemoryBootSource : IBootSource
{
    private readonly byte[] _image;

    public MemoryBootSource(byte[] image, string description = "image in memory")
    {
        _image = image ?? throw new ArgumentNullException(nameof(image));
        Description = description;
    }

    public string Kind => "memory";
    public string Description { get; }

    public byte[] ReadImage() => (byte[])_image.Clone();
}

public static class BootSourceFactory
{
    public static IBootSource Create(VmConfig config)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        config.Validate();

        string type = (config.Boot.Type ?? "").Trim().ToLowerInvariant();
        switch (type)
        {
            case "binary":
                return new BinaryBootSource(config.ResolveBootPath());
            case "disk":
            case "optical":
                throw new NotSupportedException(
                    $"boot type '{type}' is not implemented yet. Only 'binary' works today.");
            default:
                throw new InvalidOperationException(
                    $"boot.type '{config.Boot.Type}' is unknown. Known: {string.Join(", ", VmConfig.KnownBootTypes)}");
        }
    }
}
