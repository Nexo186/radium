// Pure .NET port of the Radium bytecode VM (formerly in legacy/).
// Assembly lines -> bytecode -> VCPU execution. No external dependencies.

using System.Globalization;
using System.Text.RegularExpressions;

namespace Radium.Core;

public static class Opcode
{
    public const byte Halt = 0x00;
    public const byte Load = 0x01;
    public const byte Mov = 0x02;
    public const byte Add = 0x03;
    public const byte Sub = 0x04;
    public const byte Mul = 0x05;
    public const byte Cmp = 0x06;
    public const byte Jmp = 0x07;
    public const byte Jz = 0x08;
    public const byte Jnz = 0x09;
    public const byte Push = 0x0A;
    public const byte Pop = 0x0B;
    public const byte Out = 0x0C;
}

public sealed class RadiumVm
{
    private static readonly Dictionary<string, int> Sizes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HALT"] = 1, ["LOAD"] = 6, ["MOV"] = 3, ["ADD"] = 3, ["SUB"] = 3,
        ["MUL"] = 3, ["CMP"] = 3, ["JMP"] = 3, ["JZ"] = 3, ["JNZ"] = 3,
        ["PUSH"] = 2, ["POP"] = 2, ["OUT"] = 2
    };

    private static readonly Regex RegRe = new(@"^r(\d{1,2})$", RegexOptions.Compiled);
    private static readonly Regex LabelRe = new(@"^([A-Za-z_]\w*):$", RegexOptions.Compiled);

    public byte[] Code { get; }
    public IReadOnlyDictionary<string, int> Labels { get; }

    private RadiumVm(byte[] code, Dictionary<string, int> labels)
    {
        Code = code;
        Labels = labels;
    }

    public Vcpu CreateVcpu() => new(this);

    public static RadiumVm FromAssembly(IEnumerable<string> lines)
    {
        var labels = new Dictionary<string, int>(StringComparer.Ordinal);
        var parsed = new List<(string Op, string[] Args, int Line)>();
        int offset = 0;
        int lineNo = 0;

        foreach (string rawLine in lines)
        {
            lineNo++;
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;

            var lab = LabelRe.Match(line);
            if (lab.Success)
            {
                labels[lab.Groups[1].Value] = offset;
                continue;
            }

            string[] tokens = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            string op = tokens[0].ToUpperInvariant();
            if (!Sizes.TryGetValue(op, out int size))
                throw new FormatException($"line {lineNo}: unknown opcode '{tokens[0]}'");

            parsed.Add((op, tokens.Skip(1).ToArray(), lineNo));
            offset += size;
        }

        var code = new List<byte>();
        foreach (var rec in parsed) Encode(rec.Op, rec.Args, rec.Line, labels, code);
        return new RadiumVm(code.ToArray(), labels);
    }

    public static RadiumVm FromSource(string source) =>
        FromAssembly(source.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None));

    private static int RegIndex(string tok, int line)
    {
        var m = RegRe.Match(tok);
        if (!m.Success) throw new FormatException($"line {line}: expected register like r0, got '{tok}'");
        int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        if (n < 0 || n > 15) throw new FormatException($"line {line}: register out of range: {tok}");
        return n;
    }

    private static int ResolveTarget(string tok, Dictionary<string, int> labels)
    {
        if (int.TryParse(tok, NumberStyles.None, CultureInfo.InvariantCulture, out int addr)) return addr;
        if (labels.TryGetValue(tok, out addr)) return addr;
        throw new FormatException($"unknown label '{tok}'");
    }

    private static void Encode(string op, string[] t, int line, Dictionary<string, int> labels, List<byte> code)
    {
        switch (op)
        {
            case "HALT":
                code.Add(Opcode.Halt);
                return;
            case "LOAD":
            {
                if (t.Length != 2) throw new FormatException($"line {line}: LOAD expects 'LOAD r0 imm'");
                int dst = RegIndex(t[0], line);
                if (!int.TryParse(t[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int imm))
                    throw new FormatException($"line {line}: bad immediate '{t[1]}'");
                code.Add(Opcode.Load);
                code.Add((byte)dst);
                unchecked
                {
                    code.Add((byte)(imm & 0xff));
                    code.Add((byte)((imm >> 8) & 0xff));
                    code.Add((byte)((imm >> 16) & 0xff));
                    code.Add((byte)((imm >> 24) & 0xff));
                }
                return;
            }
            case "MOV":
            case "ADD":
            case "SUB":
            case "MUL":
            case "CMP":
            {
                if (t.Length != 2 || !RegRe.IsMatch(t[0]) || !RegRe.IsMatch(t[1]))
                    throw new FormatException($"line {line}: {op} expects two registers, e.g. '{op} r0 r1'");
                byte opByte = op switch
                {
                    "MOV" => Opcode.Mov,
                    "ADD" => Opcode.Add,
                    "SUB" => Opcode.Sub,
                    "MUL" => Opcode.Mul,
                    _ => Opcode.Cmp
                };
                code.Add(opByte);
                code.Add((byte)RegIndex(t[0], line));
                code.Add((byte)RegIndex(t[1], line));
                return;
            }
            case "JMP":
            case "JZ":
            case "JNZ":
            {
                if (t.Length != 1) throw new FormatException($"line {line}: {op} expects one target");
                int target = ResolveTarget(t[0], labels);
                code.Add(op == "JMP" ? Opcode.Jmp : op == "JZ" ? Opcode.Jz : Opcode.Jnz);
                code.Add((byte)(target & 0xff));
                code.Add((byte)((target >> 8) & 0xff));
                return;
            }
            case "PUSH":
            case "POP":
            case "OUT":
            {
                if (t.Length != 1 || !RegRe.IsMatch(t[0]))
                    throw new FormatException($"line {line}: {op} expects one register");
                code.Add(op == "PUSH" ? Opcode.Push : op == "POP" ? Opcode.Pop : Opcode.Out);
                code.Add((byte)RegIndex(t[0], line));
                return;
            }
        }
    }
}

public sealed class Vcpu
{
    private readonly RadiumVm _vm;

    public Vcpu(RadiumVm vm)
    {
        _vm = vm;
    }

    public long[] Regs { get; } = new long[16];
    public int Pc { get; private set; }
    public bool Zf { get; private set; }
    public Stack<long> Stack { get; } = new();
    public bool Running { get; private set; } = true;
    public List<string> Outputs { get; } = new();

    private static int ReadS32(byte[] code, int pos)
    {
        unchecked
        {
            return (int)((uint)code[pos] | ((uint)code[pos + 1] << 8)
                | ((uint)code[pos + 2] << 16) | ((uint)code[pos + 3] << 24));
        }
    }

    private void Require(int count)
    {
        if (Pc + count > _vm.Code.Length)
            throw new InvalidOperationException($"truncated instruction at pc {Pc}");
    }

    public void Step()
    {
        byte[] code = _vm.Code;
        if (Pc < 0 || Pc >= code.Length)
            throw new InvalidOperationException($"VCPU ran off the end of the program (pc={Pc})");

        byte op = code[Pc++];
        switch (op)
        {
            case Opcode.Halt:
                Running = false;
                return;
            case Opcode.Load:
                Require(5);
                Regs[code[Pc++]] = ReadS32(code, Pc);
                Pc += 4;
                return;
            case Opcode.Mov:
            case Opcode.Add:
            case Opcode.Sub:
            case Opcode.Mul:
            case Opcode.Cmp:
            {
                Require(2);
                int dst = code[Pc++];
                int src = code[Pc++];
                switch (op)
                {
                    case Opcode.Mov: Regs[dst] = Regs[src]; break;
                    case Opcode.Add: Regs[dst] += Regs[src]; break;
                    case Opcode.Sub: Regs[dst] -= Regs[src]; break;
                    case Opcode.Mul: Regs[dst] *= Regs[src]; break;
                    default: Zf = Regs[dst] == Regs[src]; break;
                }
                return;
            }
            case Opcode.Jmp:
            case Opcode.Jz:
            case Opcode.Jnz:
            {
                Require(2);
                int target = code[Pc] | (code[Pc + 1] << 8);
                Pc += 2;
                bool take = op == Opcode.Jmp ? true : op == Opcode.Jz ? Zf : !Zf;
                if (take) Pc = target;
                return;
            }
            case Opcode.Push:
                Require(1);
                Stack.Push(Regs[code[Pc++]]);
                return;
            case Opcode.Pop:
            {
                Require(1);
                int r = code[Pc++];
                if (Stack.Count == 0) throw new InvalidOperationException("POP on empty stack");
                Regs[r] = Stack.Pop();
                return;
            }
            case Opcode.Out:
                Require(1);
                Outputs.Add(Regs[code[Pc++]].ToString(CultureInfo.InvariantCulture));
                return;
            default:
                throw new InvalidOperationException($"unknown opcode 0x{op:x2} at pc {Pc - 1}");
        }
    }

    public IReadOnlyList<string> Run()
    {
        while (Running) Step();
        return Outputs;
    }
}
