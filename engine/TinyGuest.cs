// The tiny x86 guest: proves the machine model end to end.
//
// The guest stores a message at OutputGpa, then runs int3 so the host regains
// control. This mirrors Microsoft's WinHvSampleAmd64 "RealMode" sample; no
// hypervisor code of our own.

using System.Text;

namespace Radium.Engine;

public static class TinyGuest
{
    public const ulong OutputGpa = 0x2000;
    public const int MaxMessageLength = 200;

    /// <summary>True when the Windows hypervisor is present (WHP usable).</summary>
    public static bool IsHypervisorPresent(out string detail) =>
        VirtualMachine.IsHypervisorAvailable(out detail);

    /// <summary>
    /// Builds the tiny real-mode guest: it stores <paramref name="message"/>
    /// bytes at <see cref="OutputGpa"/>, then executes int3 (breakpoint trap)
    /// so the host regains control, followed by hlt as a fallback stop.
    /// </summary>
    public static byte[] BuildMessageImage(string message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        if (message.Length > MaxMessageLength)
            throw new ArgumentException("Message too long for the guest buffer.", nameof(message));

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
        code.Add(0xCC); // int 3
        code.Add(0xF4); // hlt
        return code.ToArray();
    }

    /// <summary>Boots the tiny guest with <paramref name="message"/> and returns its output.</summary>
    public static string RunMessage(string message)
    {
        if (!IsHypervisorPresent(out string detail))
            throw new InvalidOperationException("WHP unavailable: " + detail);

        var config = new VmConfig
        {
            Name = "Radium Tiny Guest",
            MemoryMb = 1,
            Processors = 1,
            Boot = new BootConfig { Type = "binary", Path = "(in memory)" }
        };

        using var machine = new VirtualMachine(
            config,
            new MemoryBootSource(BuildMessageImage(message), "tiny guest image"));

        machine.Start();
        return machine.ReadGuestText(OutputGpa, MaxMessageLength);
    }
}
