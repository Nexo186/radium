// Management layer between the GUI and the engine.
//
// It lists, creates and deletes machines in a VmStore, and runs one machine at
// a time on a background thread. The GUI calls this class and reads its status;
// it never touches WHP.
//
// Guest output is the text at guest address 0x2000 (the tiny-guest convention).
// A real guest console comes with a later milestone.

using System.IO;
using System.Threading;

namespace Radium.Engine;

public sealed class VmManagerStatus
{
    public VmState State { get; init; }
    public string MachineName { get; init; } = "";

    /// <summary>Printable text the guest left at <see cref="VmManager.GuestOutputGpa"/>.</summary>
    public string Output { get; init; } = "";

    public string Error { get; init; } = "";
}

public sealed class VmManager
{
    public const ulong GuestOutputGpa = TinyGuest.OutputGpa;
    public const int GuestOutputLength = 4096;

    private readonly object _gate = new();
    private VirtualMachine _machine;
    private Thread _thread;
    private VmManagerStatus _status = new() { State = VmState.Stopped };

    public VmManager(VmStore store)
    {
        Store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public VmStore Store { get; }

    public VmManagerStatus Status
    {
        get { lock (_gate) return _status; }
    }

    /// <summary>True while a machine run is in progress.</summary>
    public bool IsRunning
    {
        get { lock (_gate) return _thread != null; }
    }

    /// <summary>Raised from the run thread when the state changes. Marshal to the UI thread.</summary>
    public event Action<VmManagerStatus> StatusChanged;

    public IReadOnlyList<VmConfig> List() => Store.List();

    /// <summary>Creates and saves a binary-boot machine. Throws with a user-readable reason.</summary>
    public VmConfig Create(string name, int memoryMb, string bootImagePath)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Enter a machine name.");
        string trimmed = name.Trim();

        if (Store.List().Any(c => string.Equals(c.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"A machine named '{trimmed}' already exists.");

        if (string.IsNullOrWhiteSpace(bootImagePath))
            throw new InvalidOperationException("Choose a boot image first.");

        string fullPath = Path.GetFullPath(bootImagePath);
        if (!File.Exists(fullPath))
            throw new InvalidOperationException("Boot image not found: " + fullPath);

        var config = new VmConfig
        {
            Name = trimmed,
            MemoryMb = memoryMb,
            Processors = VmConfig.SupportedProcessors,
            Boot = new BootConfig { Type = "binary", Path = fullPath }
        };
        Store.Save(config);
        return config;
    }

    public void Delete(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Select a machine first.");

        lock (_gate)
        {
            if (_thread != null && string.Equals(_status.MachineName, name, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"'{name}' is running. Stop it before you delete it.");
        }

        Store.Delete(name);
    }

    /// <summary>Boots <paramref name="config"/> on a background thread and returns at once.</summary>
    public void Start(VmConfig config)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));

        lock (_gate)
        {
            if (_thread != null)
                throw new InvalidOperationException(
                    $"'{_status.MachineName}' is running. Stop it before you start another machine.");
        }

        // Building the machine checks the config and the boot source, so a
        // config error is reported to the caller right here.
        VirtualMachine machine = VirtualMachine.Create(config);
        var thread = new Thread(() => Run(machine))
        {
            IsBackground = true,
            Name = "Radium machine: " + config.Name
        };

        lock (_gate)
        {
            if (_thread != null)
            {
                machine.Dispose();
                throw new InvalidOperationException(
                    $"'{_status.MachineName}' is running. Stop it before you start another machine.");
            }
            _machine = machine;
            _thread = thread;
        }

        Publish(new VmManagerStatus { State = VmState.Running, MachineName = config.Name });
        thread.Start();
    }

    /// <summary>Asks the running machine to stop. Safe when nothing runs.</summary>
    public void Stop()
    {
        lock (_gate) _machine?.Stop();
    }

    private void Run(VirtualMachine machine)
    {
        string output = "";
        string error = "";
        try
        {
            machine.Start();
            try
            {
                output = CleanOutput(machine.ReadGuestText(GuestOutputGpa, GuestOutputLength));
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        finally
        {
            machine.Dispose();
        }

        lock (_gate)
        {
            _machine = null;
            _thread = null;
        }

        Publish(new VmManagerStatus
        {
            State = error.Length == 0 ? VmState.Stopped : VmState.Faulted,
            MachineName = machine.Config.Name,
            Output = output,
            Error = error
        });
    }

    private void Publish(VmManagerStatus status)
    {
        lock (_gate) _status = status;
        StatusChanged?.Invoke(status);
    }

    /// <summary>Keeps printable ASCII and line breaks; drops the rest of guest memory.</summary>
    private static string CleanOutput(string raw)
    {
        var text = new System.Text.StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            if (c == '\r' || c == '\n' || c == '\t' || (c >= ' ' && c <= '~'))
                text.Append(c);
        }
        return text.ToString().TrimEnd('\r', '\n', '\t', ' ');
    }
}
