# Radium

Radium is a small VM platform: a bytecode VM core with a WinForms GUI,
built on the stack installed on this machine (Windows 11 Pro, .NET 10 SDK
with the Windows Desktop runtime).

The GUI has **no external runtime dependency** — the VM core is pure C#
(`core/`), and the GUI runs assembled programs in-process.

## Layout

- `core/` — `Radium.Core` (.NET 10 class library): assembler + VCPU interpreter
- `engine/` — `Radium.Engine`: windows-native virtualization backend. It runs real
  x86 code on the Windows Hypervisor Platform (WHP, `WinHvPlatform.dll`) through
  P/Invoke. `VirtualMachine` holds the lifecycle, `VmConfig` the machine file,
  `BootSource` the boot-image abstraction, `VmStore` a folder of machines, and
  `TinyGuest` the small real-mode guest used as a test image. `WhpNative` holds
  the native declarations.
- `gui/` — `Radium.GUI` (WinForms app): program dropdown, Open Program...,
  Run button, output text box
- `gui/Programs/` — bundled example programs (`factorial.txt`, `countdown.txt`)
- `tests/` — dependency-free C# test runner for the VM core;
  `tests/Radium.Engine.Tests/` — checks that the WHP guest boots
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
dotnet run --project tests/Radium.Engine.Tests/Radium.Engine.Tests.csproj
```

The engine test prints `SKIP` when no hypervisor is present, so it never fails
on a host without WHP.

## Machines

A machine is a JSON file. Create one with `VmStore`, or write the file by hand:

```
{
  "name": "Radium Test Machine",
  "architecture": "x86",
  "memory_mb": 256,
  "processors": 1,
  "backend": "WHP",
  "boot": { "type": "binary", "path": "boot.bin" },
  "boot_order": ["binary"]
}
```

`VmStore` keeps one file per machine in `%APPDATA%\Radium\Machines`. A relative
`boot.path` is resolved against the folder of the config file.

Supported today: `architecture` `x86`, `backend` `WHP`, `memory_mb` 1–4096,
`processors` 1, `boot.type` `binary`. Reserved for later: `boot.type` `disk`
and `optical`, `boot_order`, and more than one processor. The config refuses
them with a clear message, so the format does not need to change when they
arrive.

## Lifecycle

`new VirtualMachine(config, bootSource)` or `VirtualMachine.Open(path)`.

| Call | Effect |
|------|--------|
| `Start()` | Boots the guest on the calling thread. Returns when the guest stops or `Stop()` cancels it. |
| `Stop()` | Call from another thread. Cancels the run (WHP cancel call), state becomes `Stopped`. |
| `Reset()` | Clears the last error and boots again. |
| `Inspect()` | Returns name, state, memory, processors, boot source and last error. |
| `ReadGuestText(gpa, max)` | Reads ASCII text the guest wrote, up to a NUL byte. |

States: `Created` → `Running` → `Stopped`. Any error during `Start()` gives
`Faulted` plus `LastError`, and rethrows. Guest memory stays mapped after a run
until `Reset()` or `Dispose()`, so output can be read afterwards.

Threading: `Start()` owns the run and the WHP handles. `Stop()` and `Dispose()`
only set a flag and send the cancel call; the run thread deletes the partition
and frees the memory. `Stop()` on a machine that is not running does nothing.
`ReadGuestText()` refuses to read while the machine runs.

One virtual processor is created. `processors` accepts only 1 today.

WHP is the execution backend, not the product architecture. The machine model
in `VirtualMachine` and the `IBootSource` abstraction do not depend on it.

## Two execution environments

Radium has two separate ways to run code. Do not merge them.

| Environment | Runs | Code |
|-------------|------|------|
| Bytecode VM (`core/`) | Radium assembly | Managed C#, in-process |
| Windows guest (`engine/`) | Real x86 machine code | Windows hypervisor, WHP API |

In the GUI, the program dropdown runs bytecode programs. "WHP tiny guest"
boots the real x86 guest and shows the message it writes.

## Windows APIs used

- Windows Hypervisor Platform — virtual processor, guest memory mapping
- Present plan: Virtual Disk APIs for images, Hyper-V APIs for management,
  DirectX/WDDM for display, IOMMU for device isolation

## Legacy Node VM

The original Node.js implementation is preserved under `legacy/` and is
independent of the GUI:

```
node legacy/examples/demo.mjs
node --test legacy/tests/vm.test.mjs
```
