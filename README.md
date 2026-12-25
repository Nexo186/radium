# Radium

Radium is a small VM platform: a bytecode VM core with a WinForms GUI,
built on the stack installed on this machine (Windows 11 Pro, .NET 10 SDK
with the Windows Desktop runtime).

The Bytecode VM tab has **no external runtime dependency** — the VM core is
pure C# (`core/`) and runs assembled programs in-process. The Machines tab
and the WHP tiny guest additionally require the Windows hypervisor (WHP)
to be present.

## Layout

- `core/` — `Radium.Core` (.NET 10 class library): assembler + VCPU interpreter
- `engine/` — `Radium.Engine`: windows-native virtualization backend. It runs real
  x86 code on the Windows Hypervisor Platform (WHP, `WinHvPlatform.dll`) through
  P/Invoke. `VirtualMachine` holds the lifecycle, `VmConfig` the machine file,
  `BootSource` the boot-image abstraction, `VmStore` a folder of machines, and
  `TinyGuest` the small real-mode guest used as a test image. `WhpNative` holds
  the native declarations. `VmManager` is the small layer the GUI uses: it
  lists, creates and deletes machines and runs one at a time on a background
  thread.
- `gui/` — `Radium.GUI` (WinForms app) with two tabs: **Bytecode VM** (program
  dropdown, Open Program..., Run button, output text box) and **Machines**
  (machine list, details, Start/Stop, New/Delete, run log). `NewMachineDialog`
  collects the fields for a new machine
- `gui/Programs/` — bundled example programs (`factorial.txt`, `countdown.txt`)
- `tests/` — dependency-free C# test runner for the VM core;
  `tests/Radium.Engine.Tests/` — tests for configs, the store, the manager
  and the WHP lifecycle. 24 checks run when a hypervisor is present; 14 run
  without one (the WHP-dependent ones are skipped)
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

When no hypervisor is present the engine test prints a single `SKIP WHP
machine tests` line, skips the WHP-dependent checks, and still passes.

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

## The manager

The **Machines** tab lists the config files in `%APPDATA%\Radium\Machines`.

| Action | Effect |
|--------|--------|
| New... | Name, memory and boot image, saved as a new config file |
| Delete | Removes the config file after you confirm; the boot image stays |
| Refresh | Reads the folder again |
| Start | Runs the selected machine on a background thread. The window stays usable |
| Stop | Asks the running machine to stop |

Start is disabled while a machine runs, and Delete is refused for the running
machine. Errors appear in the machine log and in the details box.

Guest output: after a run, the manager reads printable text at guest address
`0x2000`, the address the tiny guest writes to. There is no guest console yet,
so a boot image shows its text only if it writes to that address.

The GUI calls `VmManager` only. WHP calls stay in `engine/`.

## Two execution environments

Radium has two separate ways to run code. Do not merge them.

| Environment | Runs | Code |
|-------------|------|------|
| Bytecode VM (`core/`) | Radium assembly | Managed C#, in-process |
| Windows guest (`engine/`) | Real x86 machine code | Windows hypervisor, WHP API |

In the GUI, the Bytecode VM tab runs bytecode programs. Its program dropdown
also has a "WHP tiny guest (real x86 code)" entry, which boots the real x86
guest on the calling (UI) thread and shows the message it writes. The
Machines tab runs saved machines on the real x86 machine model, on a
background thread via `VmManager`.

## Known limits

- Bytecode `Run()` has no step limit or cancellation: a program that loops
  forever (e.g. `JMP` to itself) hangs the Bytecode VM tab, because it runs
  on the UI thread. The Machines tab does not have this problem.
- Guest memory is committed up front for the full `memory_mb` (up to the
  4096 MB maximum), so a large machine commits that much host RAM at start.
- `ReadGuestText()` does not bounds-check the guest address against the
  allocated memory; callers use the fixed output address `0x2000`.
- A config file that fails to parse is silently skipped by `VmStore.List()`,
  so such a machine disappears from the list with no error shown.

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
