using Radium.Core;

static class Program
{
    static int Main()
    {
        int failed = 0;

        void Check(string name, Action action)
        {
            try
            {
                action();
                Console.WriteLine("PASS " + name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("FAIL " + name + ": " + ex.Message);
            }
        }

        static void Equal(string expected, string actual)
        {
            if (expected != actual) throw new Exception($"expected '{expected}', got '{actual}'");
        }

        static string Run(string source) =>
            string.Join(",", RadiumVm.FromSource(source).CreateVcpu().Run());

        Check("factorial(5) computes 120", () => Equal("120", Run(@"
LOAD r0 5
LOAD r1 1
LOAD r2 1
loop:
CMP r0 r2
JZ end
MUL r1 r0
SUB r0 r2
JMP loop
end:
OUT r1
HALT")));

        Check("countdown prints 3 then 2", () => Equal("3,2", Run(@"
LOAD r0 3
LOAD r1 1
loop:
OUT r0
SUB r0 r1
CMP r0 r1
JZ end
JMP loop
end:
HALT")));

        Check("LOAD/OUT/HALT round trip", () => Equal("42", Run("LOAD r0 42\nOUT r0\nHALT")));
        Check("PUSH/POP round trip", () => Equal("7", Run("LOAD r0 7\nPUSH r0\nLOAD r0 9\nPOP r1\nOUT r1\nHALT")));
        Check("negative LOAD", () => Equal("-1", Run("LOAD r0 -1\nOUT r0\nHALT")));

        Check("assembler resolves labels", () =>
        {
            var vm = RadiumVm.FromAssembly(new[] { "LOAD r0 1", "loop:", "SUB r0 r0", "JMP loop", "HALT" });
            int loop = vm.Labels["loop"];
            if (vm.Code[loop] != Opcode.Sub || vm.Code[loop + 1] != 0 || vm.Code[loop + 2] != 0)
                throw new Exception("wrong SUB encoding");
            if (vm.Code[loop + 3] != Opcode.Jmp || vm.Code[loop + 4] != (loop & 0xff) || vm.Code[loop + 5] != ((loop >> 8) & 0xff))
                throw new Exception("wrong JMP encoding");
        });

        Console.WriteLine(failed == 0 ? "All C# core tests passed." : $"{failed} test(s) failed.");
        return failed == 0 ? 0 : 1;
    }
}
