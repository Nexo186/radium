// Radium Engine on the Windows Hypervisor Platform (WHP).
//
// First milestone: create a partition, allocate + map guest memory, create one
// virtual processor, load a tiny real-mode guest, execute it, and read back
// the message it writes into guest memory. This mirrors Microsoft's
// WinHvSampleAmd64 "RealMode" sample; no hypervisor code of our own.

using System.Runtime.InteropServices;
using System.Text;

namespace Radium.Engine;

public static class TinyGuest
{
    private const ulong GuestMemorySize = 0x10000; // 64 KiB mapped at GPA 0
    private const ulong CodeGpa = 0x1000;
    private const ulong OutputGpa = 0x2000;
    private const int MaxMessageLength = 200;

    /// <summary>True when the Windows hypervisor is present (WHP usable).</summary>
    public static bool IsHypervisorPresent(out string detail)
    {
        unsafe
        {
            byte[] buffer = new byte[64];
            fixed (byte* p = buffer)
            {
                int hr = WhpNative.WHvGetCapability(WhpNative.CapabilityHypervisorPresent, p, (uint)buffer.Length, null);
                if (hr < 0)
                {
                    detail = $"WHvGetCapability failed (HRESULT 0x{hr:X8}). WHP may not be installed/enabled.";
                    return false;
                }
                bool present = BitConverter.ToInt32(buffer, 0) != 0;
                detail = present ? "Hypervisor present." : "Hypervisor not present.";
                return present;
            }
        }
    }

    /// <summary>
    /// Builds the tiny real-mode guest: it stores <paramref name="message"/>
    /// bytes at the output GPA, then executes int3 (breakpoint trap) so the
    /// host regains control, followed by hlt as a fallback stop.
    /// </summary>
    internal static byte[] BuildGuestCode(string message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        if (message.Length > MaxMessageLength) throw new ArgumentException("Message too long for the guest buffer.", nameof(message));

        var code = new List<byte>();
        for (int i = 0; i < message.Length; i++)
        {
            char c = message[i];
            if (c > 0x7f) throw new ArgumentException("Guest message must be ASCII.", nameof(message));
            ulong addr = OutputGpa + (ulong)i;
            // mov byte ptr [addr], imm8   (16-bit direct addressing, DS segment)
            code.Add(0xC6);
            code.Add(0x06);
            code.Add((byte)(addr & 0xff));
            code.Add((byte)((addr >> 8) & 0xff));
            code.Add((byte)c);
        }
        code.Add(unchecked((byte)0xCC)); // int 3
        code.Add(0xF4);                  // hlt
        return code.ToArray();
    }

    /// <summary>Boots the tiny guest with <paramref name="message"/> and returns its output.</summary>
    public static string RunMessage(string message)
    {
        if (!IsHypervisorPresent(out string detail))
            throw new InvalidOperationException("WHP unavailable: " + detail);

        byte[] guestCode = BuildGuestCode(message);
        IntPtr partition = IntPtr.Zero;
        IntPtr memory = IntPtr.Zero;
        bool vpCreated = false;

        try
        {
            WhpNative.Check(WhpNative.WHvCreatePartition(out partition), "WHvCreatePartition");

            SetU32Property(partition, WhpNative.PropertyProcessorCount, 1);
            SetU32Property(partition, WhpNative.PropertyLocalApicEmulationMode, WhpNative.LocalApicXApic);
            SetU64Property(partition, WhpNative.PropertyExtendedVmExits, WhpNative.ExtendedExitException);
            SetU64Property(partition, WhpNative.PropertyExceptionExitBitmap, 1UL << WhpNative.ExceptionBreakpointTrap);

            WhpNative.Check(WhpNative.WHvSetupPartition(partition), "WHvSetupPartition");
            WhpNative.Check(WhpNative.WHvCreateVirtualProcessor(partition, 0, 0), "WHvCreateVirtualProcessor");
            vpCreated = true;

            memory = WhpNative.AllocMemory(GuestMemorySize);
            Marshal.Copy(guestCode, 0, IntPtr.Add(memory, (int)CodeGpa), guestCode.Length);

            WhpNative.Check(
                WhpNative.WHvMapGpaRange(partition, memory, 0, GuestMemorySize,
                    WhpNative.MapRead | WhpNative.MapWrite | WhpNative.MapExecute),
                "WHvMapGpaRange");

            SetInitialRegisters(partition);
            RunUntilBreakpoint(partition);

            // Read the message the guest stored at the output GPA.
            int length = 0;
            while (length < MaxMessageLength && Marshal.ReadByte(IntPtr.Add(memory, (int)OutputGpa + length)) != 0)
                length++;
            byte[] output = new byte[length];
            Marshal.Copy(IntPtr.Add(memory, (int)OutputGpa), output, 0, length);
            return Encoding.ASCII.GetString(output);
        }
        finally
        {
            if (vpCreated) WhpNative.WHvDeleteVirtualProcessor(partition, 0);
            WhpNative.FreeMemory(memory);
            if (partition != IntPtr.Zero) WhpNative.WHvDeletePartition(partition);
        }
    }

    private static void SetU32Property(IntPtr partition, int code, uint value)
    {
        byte[] buffer = BitConverter.GetBytes(value);
        unsafe
        {
            fixed (byte* p = buffer)
            {
                WhpNative.Check(WhpNative.WHvSetPartitionProperty(partition, code, p, (uint)buffer.Length),
                    $"WHvSetPartitionProperty(0x{code:X})");
            }
        }
    }

    private static void SetU64Property(IntPtr partition, int code, ulong value)
    {
        byte[] buffer = BitConverter.GetBytes(value);
        unsafe
        {
            fixed (byte* p = buffer)
            {
                WhpNative.Check(WhpNative.WHvSetPartitionProperty(partition, code, p, (uint)buffer.Length),
                    $"WHvSetPartitionProperty(0x{code:X})");
            }
        }
    }

    private static void SetInitialRegisters(IntPtr partition)
    {
        // Real mode: CS base 0 with RIP = code GPA; DS/ES/SS base 0 covering the
        // 64 KiB guest. CS attributes 0x9B (present, code, execute/read),
        // DS/ES/SS attributes 0x93 (present, data, read/write).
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
        values[4].Reg64 = CodeGpa;   // RIP (offset from CS base 0)
        values[5].Reg64 = 0xFFFE;    // RSP

        unsafe
        {
            fixed (int* n = names)
            fixed (WhpNative.RegisterValue* v = values)
            {
                WhpNative.Check(
                    WhpNative.WHvSetVirtualProcessorRegisters(partition, 0, n, (uint)names.Length, v),
                    "WHvSetVirtualProcessorRegisters");
            }
        }
    }

    private static void RunUntilBreakpoint(IntPtr partition)
    {
        byte[] exitContext = new byte[WhpNative.ExitContextSize];
        unsafe
        {
            fixed (byte* p = exitContext)
            {
                WhpNative.Check(WhpNative.WHvRunVirtualProcessor(partition, 0, p, (uint)exitContext.Length),
                    "WHvRunVirtualProcessor");
            }
        }

        int reason = BitConverter.ToInt32(exitContext, 0);
        if (reason == WhpNative.ExitReasonHalt)
            return;
        if (reason != WhpNative.ExitReasonException)
            throw new InvalidOperationException(
                $"Guest exited with unexpected reason 0x{reason:X8}.");

        // ExitContext layout: ExitReason(4) + Reserved(4) + VpContext(40), then
        // the VpException union member. Within WHV_VP_EXCEPTION_CONTEXT,
        // ExceptionType is at offset 24 (after 1+3+16+4 bytes).
        byte exceptionType = exitContext[48 + 24];
        if (exceptionType == WhpNative.ExceptionBreakpointTrap)
            return;
        throw new InvalidOperationException(
            $"Guest raised unexpected exception type {exceptionType}.");
    }
}
