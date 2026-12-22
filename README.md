# Radium

Radium is a small VM platform: a bytecode VM core with a WinForms GUI,
built on the stack installed on this machine (Windows 11 Pro, .NET 10 SDK
with the Windows Desktop runtime).

The GUI has **no external runtime dependency** — the VM core is pure C#
(`core/`), and the GUI runs assembled programs in-process.

## Layout

- `core/` — `Radium.Core` (.NET 10 class library): assembler + VCPU interpreter
- `gui/` — `Radium.GUI` (WinForms app): program dropdown, Open Program...,
  Run button, output text box
- `gui/Programs/` — bundled example programs (`factorial.txt`, `countdown.txt`)
- `tests/` — dependency-free C# test runner for the VM core
- `legacy/` — the original Node.js bytecode VM (moved here; no longer used by the GUI)

## Instruction set (assembly lines)

| Line             | Meaning                          |
|------------------|----------------------------------|
| `HALT`           | stop the VM                      |
| `LOAD r0 5`      | r0 = 5                           |
| `MOV r0 r1`      | r0 = r1                          |
| `ADD r0 r1`      | r0 += r1                         |
| `SUB r0 r1`      | r0 -= r1                         |
| `MUL r0 r1`      | r0 *= r1                         |
| `CMP r0 r1`      | set zf if r0 == r1               |
| `JMP loop`       | jump to label/address            |
| `JZ loop`        | jump if zf                       |
| `JNZ loop`       | jump if !zf                      |
| `PUSH r0`        | push r0 on value stack           |
| `POP r0`         | r0 = pop                         |
| `OUT r0`         | record r0 in outputs            |

Labels are declared on their own line, e.g. `loop:`.

## Build and test (on this machine)

```
dotnet build gui/Radium.GUI.csproj
dotnet run --project gui
dotnet run --project tests/Radium.Core.Tests.csproj
```

## Legacy Node VM

The original Node.js implementation is preserved under `legacy/` and is
independent of the GUI:

```
node legacy/examples/demo.mjs
node --test legacy/tests/vm.test.mjs
```
