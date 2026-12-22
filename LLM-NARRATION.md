# Radium — LLM briefing

## What it is

Radium is a minimal, VirtualBox-inspired VM platform core, implemented in
Node.js (ES modules, no dependencies). It targets this machine (Windows 10)
and uses the locally available Node.js (v26). It is not a full OS/hypervisor;
it is a self-contained demo platform: a small bytecode VM plus the
scaffolding that mirrors VirtualBox's layering (VMM → Machine → VCPU → VM,
with a Console device).

Note: MinGW gcc exists on the machine but produces Windows `.exe` files
that nothing here can execute (no Wine/WSL), so Node.js was chosen as the
runnable stack.

## Repository

- Path: `D:\develop\Radium`
- Remote: https://github.com/Nexo186/radium (branch `main`)
- Stack: Node.js only. A .NET WinForms GUI also lives in `gui/` (dotnet 10
  SDK with the Windows Desktop runtime is installed).

## Layout

- `src/asm.js` — assembler: instruction lines → bytecode (labels, immediates)
- `src/vcpu.js` — VCPU: 16 registers (r0–r15), `zf` flag, value stack, and the
  step-by-step interpreter; `runVcpu()` runs a VCPU until HALT
- `src/vm.js` — VM: wraps assembled bytecode; `createVcpu()` makes a VCPU
- `src/machine.js` — Machine: owns vCPUs + a console device
- `src/vmm.js` — VMM: `createMachine()`, `listMachines()`, `runAll()`
- `src/devices.js` — ConsoleDevice (writes to stdout)
- `examples/demo.mjs` — demo: factorial(5) → `120`, countdown (3, 2)
- `examples/vm-run.mjs` — run a single program from a .txt file
  (`node examples/vm-run.mjs <file>`)
- `examples/factorial.txt`, `examples/countdown.txt` — example programs
- `gui/` — WinForms GUI (program dropdown, Run button, output textbox)
- `tests/vm.test.mjs` — node:test tests (5 tests, all passing)

## Instruction set (assembly lines)

`HALT`, `LOAD r0 5`, `MOV r0 r1`, `ADD r0 r1`, `SUB r0 r1`, `MUL r0 r1`,
`CMP r0 r1`, `JMP label`, `JZ label`, `JNZ label`, `PUSH r0`, `POP r0`,
`OUT r0`. Labels are declared on their own line, e.g. `loop:`.

## Usage

- `node examples/demo.mjs`
- `node --test tests/vm.test.mjs`
- `node examples/vm-run.mjs examples/factorial.txt`
- `dotnet build gui/Radium.GUI.csproj` then `dotnet run --project gui`

## Notes

- The GUI spawns `node` processes to run programs (repo root is located by
  walking up to the folder containing `package.json`).
- `bin/` and `obj/` are git-ignored via `.gitignore`.
