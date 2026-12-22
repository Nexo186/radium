// P/Invoke definitions for the Windows Hypervisor Platform (WHP),
// WinHvPlatform.dll. Values/layouts follow Microsoft's
// WinHvSampleAmd64.cpp sample and winhvplatformdefs.h.

using System.Runtime.InteropServices;

namespace Radium.Engine;

internal static partial class WhpNative
{
    private const string Lib = "WinHvPlatform.dll";

    // WHV_CAPABILITY_CODE
    internal const int CapabilityHypervisorPresent = 0x00000000;

    // WHV_PARTITION_PROPERTY_CODE
    internal const int PropertyProcessorCount = 0x00001fff;
    internal const int PropertyExtendedVmExits = 0x00000001;
    internal const int PropertyExceptionExitBitmap = 0x00000002;
    internal const int PropertyLocalApicEmulationMode = 0x00001005;

    // WHV_MAP_GPA_RANGE_FLAGS
    internal const int MapRead = 0x00000001;
    internal const int MapWrite = 0x00000002;
    internal const int MapExecute = 0x00000004;

    // WHV_RUN_VP_EXIT_REASON (x64)
    internal const int ExitReasonException = 0x00001002;
    internal const int ExitReasonHalt = 0x00000008;
    internal const int ExitReasonCanceled = 0x00002001;

    // WHV_X64_EXCEPTION_TYPE
    internal const byte ExceptionBreakpointTrap = 0x03;

    // WHV_REGISTER_NAME (x64) — needed subset.
    internal const int RegRax = 0x00000000;
    internal const int RegRsp = 0x00000004;
    internal const int RegRip = 0x00000010;
    internal const int RegEs = 0x00000012;
    internal const int RegCs = 0x00000013;
    internal const int RegSs = 0x00000014;
    internal const int RegDs = 0x00000015;

    // WHV_X64_LOCAL_APIC_EMULATION_MODE
    internal const int LocalApicXApic = 1;

    // ExtendedVmExits bit for ExceptionExit (bit 2).
    internal const ulong ExtendedExitException = 1UL << 2;

    internal const int ExitContextSize = 224; // sizeof(WHV_RUN_VP_EXIT_CONTEXT) on x64

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    internal struct SegmentRegister
    {
        [FieldOffset(0)] public ulong Base;
        [FieldOffset(8)] public uint Limit;
        [FieldOffset(12)] public ushort Selector;
        [FieldOffset(14)] public ushort Attributes;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    internal struct TableRegister
    {
        [FieldOffset(6)] public ushort Limit;
        [FieldOffset(8)] public ulong Base;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    internal struct RegisterValue
    {
        [FieldOffset(0)] public ulong Reg64;
        [FieldOffset(0)] public SegmentRegister Segment;
        [FieldOffset(0)] public TableRegister Table;
    }

    internal static void Check(int hr, string api)
    {
        if (hr < 0)
            throw new InvalidOperationException($"{api} failed (HRESULT 0x{hr:X8})");
    }

    [LibraryImport(Lib, SetLastError = false)]
    internal static unsafe partial int WHvGetCapability(int capabilityCode, byte* capability, uint capabilitySize, uint* bytesWritten);

    [LibraryImport(Lib, SetLastError = false)]
    internal static partial int WHvCreatePartition(out IntPtr partition);

    [LibraryImport(Lib, SetLastError = false)]
    internal static unsafe partial int WHvSetPartitionProperty(IntPtr partition, int propertyCode, byte* propertyBuffer, uint bufferSizeInBytes);

    [LibraryImport(Lib, SetLastError = false)]
    internal static partial int WHvSetupPartition(IntPtr partition);

    [LibraryImport(Lib, SetLastError = false)]
    internal static partial int WHvDeletePartition(IntPtr partition);

    [LibraryImport(Lib, SetLastError = false)]
    internal static partial int WHvCreateVirtualProcessor(IntPtr partition, uint vpIndex, uint flags);

    [LibraryImport(Lib, SetLastError = false)]
    internal static partial int WHvDeleteVirtualProcessor(IntPtr partition, uint vpIndex);

    [LibraryImport(Lib, SetLastError = false)]
    internal static partial int WHvMapGpaRange(IntPtr partition, IntPtr virtualAddress, ulong guestPhysicalAddress, ulong sizeInBytes, int flags);

    [LibraryImport(Lib, SetLastError = false)]
    internal static unsafe partial int WHvSetVirtualProcessorRegisters(IntPtr partition, uint vpIndex, int* registerNames, uint registerCount, RegisterValue* registerValues);

    [LibraryImport(Lib, SetLastError = false)]
    internal static unsafe partial int WHvGetVirtualProcessorRegisters(IntPtr partition, uint vpIndex, int* registerNames, uint registerCount, RegisterValue* registerValues);

    [LibraryImport(Lib, SetLastError = false)]
    internal static unsafe partial int WHvRunVirtualProcessor(IntPtr partition, uint vpIndex, byte* exitContext, uint exitContextSizeInBytes);

    [LibraryImport(Lib, SetLastError = false)]
    internal static partial int WHvCancelRunVirtualProcessor(IntPtr partition, uint vpIndex, uint flags);

    private const uint MemCommit = 0x00001000;
    private const uint MemRelease = 0x00008000;
    private const uint PageReadWrite = 0x04;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint allocationType, uint protect);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool VirtualFree(IntPtr address, UIntPtr size, uint freeType);

    internal static IntPtr AllocMemory(ulong size)
    {
        IntPtr p = VirtualAlloc(IntPtr.Zero, (UIntPtr)size, MemCommit, PageReadWrite);
        if (p == IntPtr.Zero)
            throw new InvalidOperationException("VirtualAlloc failed (guest memory)");
        return p;
    }

    internal static void FreeMemory(IntPtr p)
    {
        if (p != IntPtr.Zero) VirtualFree(p, UIntPtr.Zero, MemRelease);
    }
}
