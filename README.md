# Radium

A VM platform core, inspired by the architecture of VirtualBox
(VMM -> Machine -> VCPU, plus devices), built with the stack that exists
on this machine: Node.js (ES modules, no dependencies).

## Layout

- `src/asm.js` - assembler: turns instruction lines into VM bytecode
- `src/vcpu.js` - VCPU: register/flag/stack state plus the interpreter (`step`)
- `src/vm.js` - VM: wraps assembled bytecode, creates VCPUs
- `src/machine.js` - Machine: a guest platform (vCPUs + console device)
- `src/vmm.js` - VMM: creates/manages machines, runs all vCPUs
- `src/devices.js` - ConsoleDevice
- `examples/demo.mjs` - demo: factorial(5) and a countdown
- `examples/vm-run.mjs` - run a single program from a .txt file
- `examples/factorial.txt`, `examples/countdown.txt` - example programs
- `gui/` - WinForms GUI (see below)
- `tests/vm.test.mjs` - tests (node:test)

## Instruction set

| Line             | Meaning                          | Encoding                  |
|------------------|----------------------------------|---------------------------|
| `HALT`           | stop the VM                      | 1 byte                    |
| `LOAD r0 5`      | r0 = 5                           | opcode, dst, imm32        |
| `MOV r0 r1`      | r0 = r1                          | opcode, dst, src          |
| `ADD r0 r1`      | r0 += r1                         | opcode, dst, src          |
| `SUB r0 r1`      | r0 -= r1                         | opcode, dst, src          |
| `MUL r0 r1`      | r0 *= r1                         | opcode, dst, src          |
| `CMP r0 r1`      | set zf if r0 == r1              | opcode, dst, src          |
| `JMP loop`       | jump to label/address           | opcode, addr16            |
| `JZ loop`        | jump if zf                      | opcode, addr16            |
| `JNZ loop`       | jump if !zf                     | opcode, addr16            |
| `PUSH r0`        | push r0 on value stack          | opcode, reg               |
| `POP r0`         | r0 = pop                        | opcode, reg               |
| `OUT r0`         | record r0 in outputs           | opcode, reg               |

Labels are declared on their own line, e.g. `loop:`.

## Build / run (on this machine)

No build step; run with Node:

```
node examples/demo.mjs
```

Run tests:

```
node --test tests/vm.test.mjs
```

## GUI

A WinForms front-end lives in `gui/`. It has a program dropdown (Demo,
factorial, countdown, or Custom via Open Program...) and a Run button;
the chosen program's output appears in a text box.

Build and run it (requires the .NET SDK with the Windows Desktop runtime,
which is installed on this machine):

```
dotnet build gui/Radium.GUI.csproj
dotnet run --project gui
```

Individual programs can be run without the GUI:

```
node examples/vm-run.mjs examples/factorial.txt
node examples/vm-run.mjs examples/countdown.txt
```
