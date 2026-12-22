// One Radium machine on the Windows Hypervisor Platform (WHP).
//
// The machine model is small by design: x86 real mode, no firmware, no PCI,
// no disk. The boot image is copied to GPA 0x1000 and executed from there.
//
// Lifecycle:
//   Created -> Start() -> Running -> (guest stops, or Stop() cancels) -> Stopped
//   Any error during Start() -> Faulted, with the reason in LastError.
//   Reset() clears the error and boots again.
//
// Start() runs the guest on the calling thread and returns when the guest
// stops. Stop() must be called from another thread; it cancels the run with
// WHvCancelRunVirtualProcessor.
//
// WHP is only the execution backend here. This class holds the machine model:
// config, state, guest memory and the boot source. A different backend would
// replace the native calls, not this class.

using System.Runtime.InteropServices;
using System.Text;

namespace Radium.Engine;

public enum VmState
{
    Created,
    Running,
    Stopped,
    Faulted
}

public sealed class VmInspection
{
    public string Name { get; init; } = "";
    public VmState State { get; init; }
    public string Architecture { get; init; } = "";
    public string Backend { get; init; } = "";
    public int MemoryMb { get; init; }
    public int Processors { get; init; }
    public string Boot { get; init; } = "";
    public string LastError { get; init; } = "";

    public override string ToString()
    {
        string text = $"{Name}: {State}, {Architecture}, {MemoryMb} MB, {Processors} CPU, {Backend}, boot {Boot}";
        return LastError.Length == 0 ? text : text + ", last error: " + LastError;
    }
}

public sealed class VirtualMachine : IDisposable
{
    /// <summary>Guest physical address the boot image is loaded at.</summary>
    public const ulong BootAddress = 0x1000;

    private readonly object _gate = new();
    private readonly IBootSource _boot;
    private IntPtr _partition = IntPtr.Zero;
    private IntPtr _memory = IntPtr.Zero;
    private volatile bool _stopRequested;
    private bool _disposeRequested;
    private volatile VmState _state = VmState.Created;
    private string _lastError = "";

    public VirtualMachine(VmConfig config, IBootSource boot)
    {
        Config = config ?? throw new ArgumentNullException(nameof(config));
        Config.Validate();
        _boot = boot ?? throw new ArgumentNullException(nameof(boot));
    }

    public VmConfig Config { get; }
    public VmState State => _state;
    public string LastError => _lastError;

    /// <summary>Builds a machine whose boot image comes from <see cref="BootSourceFactory"/>.</summary>
    public static VirtualMachine Create(VmConfig config) =>
        new(config, BootSourceFactory.Create(config));

    /// <summary>Loads a config file and builds its machine.</summary>
    public static VirtualMachine Open(string configPath) =>
        Create(VmConfig.Load(configPath));

    public static bool IsHypervisorAvailable(out string detail)
    {
        unsafe
        {
            byte[] buffer = new byte[64];
            fixed (byte* p = buffer)
            {
                int hr = WhpNative.WHvGetCapability(WhpNative.CapabilityHypervisorPresent, p, (uint)buffer.Length, null);
                if (hr < 0)
                {
                    detail = $"WHvGetCapability failed (HRESULT 0x{hr:X8}). WHP may not be installed or enabled.";
                    return false;
                }
                bool present = BitConverter.ToInt32(buffer, 0) != 0;
                detail = present ? "Hypervisor present." : "Hypervisor not present.";
                return present;
            }
        }
    }

    public VmInspection Inspect() => new()
    {
        Name = Config.Name,
        State = _state,
        Architecture = Config.Architecture,
        Backend = Config.Backend,
        MemoryMb = Config.MemoryMb,
        Processors = Config.Processors,
        Boot = _boot.Kind + " (" + _boot.Description + ")",
        LastError = _lastError
    };

    /// <summary>Boots the machine. Returns when the guest stops or Stop() cancels it.</summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_state == VmState.Running)
                throw new InvalidOperationException($"{Config.Name}: the machine is already running.");
            _state = VmState.Running;
            _stopRequested = false;
            _disposeRequested = false;
            _lastError = "";
        }

        try
        {
            if (!IsHypervisorAvailable(out string detail))
                throw new InvalidOperationException("WHP unavailable: " + detail);

            ReleaseMemory();

            byte[] image = _boot.ReadImage();
            ulong memoryBytes = (ulong)Config.MemoryMb * 1024UL * 1024UL;
            if (image.Length == 0)
                throw new InvalidOperationException($"{Config.Name}: the boot image is empty.");
            if ((ulong)image.Length > memoryBytes - BootAddress)
                throw new InvalidOperationException(
                    $"{Config.Name}: the boot image ({image.Length} bytes) does not fit in {Config.MemoryMb} MB of guest memory.");

            WhpNative.Check(WhpNative.WHvCreatePartition(out IntPtr partition), "WHvCreatePartition");
            lock (_gate) _partition = partition;

            SetU32Property(WhpNative.PropertyProcessorCount, (uint)Config.Processors);
            SetU32Property(WhpNative.PropertyLocalApicEmulationMode, WhpNative.LocalApicXApic);
            SetU64Property(WhpNative.PropertyExtendedVmExits, WhpNative.ExtendedExitException);
            SetU64Property(WhpNative.PropertyExceptionExitBitmap, 1UL << WhpNative.ExceptionBreakpointTrap);

            WhpNative.Check(WhpNative.WHvSetupPartition(_partition), "WHvSetupPartition");
            WhpNative.Check(WhpNative.WHvCreateVirtualProcessor(_partition, 0, 0), "WHvCreateVirtualProcessor");

            _memory = WhpNative.AllocMemory(memoryBytes);
            Marshal.Copy(image, 0, IntPtr.Add(_memory, (int)BootAddress), image.Length);

            WhpNative.Check(
                WhpNative.WHvMapGpaRange(_partition, _memory, 0, memoryBytes,
                    WhpNative.MapRead | WhpNative.MapWrite | WhpNative.MapExecute),
                "WHvMapGpaRange");

            SetInitialRegisters();
            RunLoop();

            lock (_gate) _state = VmState.Stopped;
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                _lastError = ex.Message;
                _state = VmState.Faulted;
            }
            throw;
        }
        finally
        {
            ReleasePartition();

            bool disposeRequested;
            lock (_gate) disposeRequested = _disposeRequested;
            if (disposeRequested) ReleaseMemory();
        }
    }

    /// <summary>
    /// Asks the running guest to stop. Call it from another thread while
    /// Start() runs. The run ends with the Canceled exit reason.
    ///
    /// Best effort: if the run ends at the same moment, the cancel call is
    /// ignored and nothing is thrown.
    /// </summary>
    public void Stop()
    {
        lock (_gate)
        {
            _stopRequested = true;
            if (_state != VmState.Running || _partition == IntPtr.Zero) return;

            WhpNative.WHvCancelRunVirtualProcessor(_partition, 0, 0);
        }
    }

    /// <summary>Clears the last error and boots the machine again.</summary>
    public void Reset()
    {
        if (_state == VmState.Running)
            throw new InvalidOperationException($"{Config.Name}: stop the machine before reset.");
        lock (_gate) _lastError = "";
        Start();
    }

    /// <summary>Reads ASCII text the guest wrote at a guest physical address, up to a NUL byte.</summary>
    public string ReadGuestText(ulong guestPhysicalAddress, int maxLength)
    {
        if (maxLength <= 0) throw new ArgumentOutOfRangeException(nameof(maxLength));
        if (_state == VmState.Running)
            throw new InvalidOperationException($"{Config.Name}: stop the machine before reading guest memory.");
        if (_memory == IntPtr.Zero)
            throw new InvalidOperationException($"{Config.Name}: no guest memory. Start the machine first.");

        var text = new StringBuilder(maxLength);
        for (int i = 0; i < maxLength; i++)
        {
            byte b = Marshal.ReadByte(_memory, (int)guestPhysicalAddress + i);
            if (b == 0) break;
            text.Append((char)b);
        }
        return text.ToString();
    }

    /// <summary>
    /// Frees the guest memory. If a run is in progress on another thread, this
    /// only asks the run to end; the run frees the memory when it finishes.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_state == VmState.Running)
            {
                // The run owns the partition. Do not delete handles under a
                // running virtual processor.
                _disposeRequested = true;
                _stopRequested = true;
                if (_partition != IntPtr.Zero)
                    WhpNative.WHvCancelRunVirtualProcessor(_partition, 0, 0);
                return;
            }
        }

        ReleasePartition();
        ReleaseMemory();
    }

    private void RunLoop()
    {
        byte[] exitContext = new byte[WhpNative.ExitContextSize];

        while (!_stopRequested)
        {
            unsafe
            {
                fixed (byte* p = exitContext)
                {
                    WhpNative.Check(
                        WhpNative.WHvRunVirtualProcessor(_partition, 0, p, (uint)exitContext.Length),
                        "WHvRunVirtualProcessor");
                }
            }

            int reason = BitConverter.ToInt32(exitContext, 0);
            if (reason == WhpNative.ExitReasonHalt) return;
            if (reason == WhpNative.ExitReasonCanceled) return;

            if (reason == WhpNative.ExitReasonException)
            {
                // ExitContext layout: ExitReason(4) + Reserved(4) + VpContext(40),
                // then the union. ExceptionType is 24 bytes into
                // WHV_VP_EXCEPTION_CONTEXT.
                byte exceptionType = exitContext[48 + 24];
                if (exceptionType == WhpNative.ExceptionBreakpointTrap) return;
                throw new InvalidOperationException(
                    $"{Config.Name}: the guest raised exception type {exceptionType}.");
            }

            throw new InvalidOperationException(
                $"{Config.Name}: the guest exited with unexpected reason 0x{reason:X8}.");
        }
    }

    private void SetU32Property(int code, uint value)
    {
        byte[] buffer = BitConverter.GetBytes(value);
        unsafe
        {
            fixed (byte* p = buffer)
            {
                WhpNative.Check(WhpNative.WHvSetPartitionProperty(_partition, code, p, (uint)buffer.Length),
                    $"WHvSetPartitionProperty(0x{code:X})");
            }
        }
    }

    private void SetU64Property(int code, ulong value)
    {
        byte[] buffer = BitConverter.GetBytes(value);
        unsafe
        {
            fixed (byte* p = buffer)
            {
                WhpNative.Check(WhpNative.WHvSetPartitionProperty(_partition, code, p, (uint)buffer.Length),
                    $"WHvSetPartitionProperty(0x{code:X})");
            }
        }
    }

    private void SetInitialRegisters()
    {
        // Real mode: CS base 0 with RIP = BootAddress; DS/ES/SS base 0 covering
        // the first 64 KiB. CS attributes 0x9B (present, code,
        // execute/read), DS/ES/SS attributes 0x93 (present, data, read/write).
        int[] names =
        {
            WhpNative.RegCs, WhpNative.RegDs, WhpNative.RegEs, WhpNative.RegSs,
            WhpNative.RegRip, WhpNative.RegRsp
        };
        var values = new WhpNative.RegisterValue[names.Length];
        values[0].Segment = new WhpNative.SegmentRegister { Base = 0, Limit = 0xFFFF, Selector = 0, Attributes = 0x9B };
        values[1].Segment = new WhpNative.SegmentRegister { Base = 0, Limit = 0xFFFF, Selector = 0, Attributes = 0x93 };
        values[2].Segment = values[1].Segment;
        values[3].Segment = values[1].Segment;
        values[4].Reg64 = BootAddress;
        values[5].Reg64 = 0xFFFE;

        unsafe
        {
            fixed (int* n = names)
            fixed (WhpNative.RegisterValue* v = values)
            {
                WhpNative.Check(
                    WhpNative.WHvSetVirtualProcessorRegisters(_partition, 0, n, (uint)names.Length, v),
                    "WHvSetVirtualProcessorRegisters");
            }
        }
    }

    private void ReleasePartition()
    {
        IntPtr partition;
        lock (_gate)
        {
            partition = _partition;
            _partition = IntPtr.Zero;
        }
        if (partition == IntPtr.Zero) return;

        // Errors are ignored: a processor that was never created is fine here.
        for (uint i = 0; i < (uint)Config.Processors; i++)
            WhpNative.WHvDeleteVirtualProcessor(partition, i);
        WhpNative.WHvDeletePartition(partition);
    }

    private void ReleaseMemory()
    {
        if (_memory != IntPtr.Zero)
        {
            WhpNative.FreeMemory(_memory);
            _memory = IntPtr.Zero;
        }
    }
}
