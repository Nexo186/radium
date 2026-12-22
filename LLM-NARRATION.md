# Radium — LLM briefing

## What it is

Radium is a small VM platform with a WinForms GUI, built with the stack on
this machine (Windows 11 Pro, .NET 10 SDK with the Windows Desktop runtime).
It is a self-contained bytecode VM plus a GUI front-end — not a hypervisor.

The GUI has no external runtime dependency: the VM core is pure C#
(`core/Radium.Core`, .NET 10) and runs programs in-process. The original
Node.js implementation is preserved under `legacy/` and is no longer used by
the GUI.

## Repository

- Path: `D:\develop\Radium`
- Remote: https://github.com/Nexo186/radium (branch `main`)
- Stack: C# / .NET 10 WinForms + .NET 10 class library. No NuGet packages.

## Layout

- `core/Radium.Core.csproj`, `core/VmCore.cs` — assembler (lines → bytecode),
  `RadiumVm`, and `Vcpu` (16 registers r0–r15, `zf`, value stack, `Step`/`Run`)
- `gui/Radium.GUI.csproj`, `gui/Program.cs`, `gui/Form1.cs` — WinForms GUI with
  two tabs. **Bytecode VM**: program dropdown (Demo, factorial, countdown,
  Custom...), Open Program..., Run button, output text box. **Machines**: saved
  machine list, details box, Start/Stop, New.../Delete/Refresh, run log; errors
  are shown in the log and in message boxes
- `gui/NewMachineDialog.cs` — name, memory and boot image for a new machine
- `gui/Programs/factorial.txt`, `gui/Programs/countdown.txt` — bundled examples
- `tests/Radium.Core.Tests.csproj`, `tests/Program.cs` — dependency-free C#
  test runner for the VM core (6 passing tests)
- `engine/` — windows-native virtualization backend on the Windows Hypervisor
  Platform (WHP, P/Invoke into `WinHvPlatform.dll`):
  - `VirtualMachine.cs` — lifecycle (`Created`/`Running`/`Stopped`/`Faulted`),
    `Start`/`Stop`/`Reset`/`Inspect`, guest memory sized from `memory_mb`, one
    VP (VP0), boot image copied to GPA 0x1000 and run in real mode. The run
    thread owns the WHP handles; `Stop`/`Dispose` only set a flag and send the
    cancel call
  - `VmConfig.cs` — the JSON machine file (`name`, `architecture`, `memory_mb`,
    `processors`, `backend`, `boot{type,path}`, reserved `boot_order`),
    snake_case JSON, validation, relative boot paths from the config folder
  - `BootSource.cs` — `IBootSource` abstraction; `BinaryBootSource`,
    `MemoryBootSource`; `BootSourceFactory` refuses `disk`/`optical` for now
  - `VmStore.cs` — one config file per machine under `%APPDATA%\Radium\Machines`
  - `TinyGuest.cs` — real-mode test guest: writes a message at GPA 0x2000, int3
  - `WhpNative.cs` — native declarations
  - `VmManager.cs` — the layer the GUI uses: `List`/`Create`/`Delete` through a
    `VmStore`, and `Start`/`Stop` of one machine at a time on a background
    thread. Publishes a `VmManagerStatus` (state, machine name, guest output,
    error) and raises `StatusChanged`; the GUI marshals it to the UI thread
- `tests/Radium.Engine.Tests/` — 24 tests: config parsing/validation, boot
  factory, store, manager (create/list/delete, duplicate name, run and output,
  stop, refuse a second start), and the WHP lifecycle (boot, inspect, reset,
  stop of a spinning guest from another thread, dispose during a run, fault
  and recovery). WHP tests print SKIP on a host without the hypervisor
- `legacy/` — original Node.js bytecode VM (`src/`, `examples/`, `tests/`,
  `package.json`, `README.md`), kept for reference; still runnable with Node

## Instruction set (assembly lines)

`HALT`, `LOAD r0 5`, `MOV r0 r1`, `ADD r0 r1`, `SUB r0 r1`, `MUL r0 r1`,
`CMP r0 r1`, `JMP label`, `JZ label`, `JNZ label`, `PUSH r0`, `POP r0`,
`OUT r0`. Labels are declared on their own line, e.g. `loop:`.

## Usage

- `dotnet build gui/Radium.GUI.csproj`
- `dotnet run --project gui`
- `dotnet run --project tests/Radium.Core.Tests.csproj`
- `dotnet run --project tests/Radium.Engine.Tests/Radium.Engine.Tests.csproj`
- Legacy: `node legacy/examples/demo.mjs`, `node --test legacy/tests/vm.test.mjs`

## Architecture rule

Keep the two execution environments separate. `Radium.Core` is a bytecode VM
for Radium assembly, in managed C#. `Radium.Engine` is the machine engine for
real x86 code and calls the Windows hypervisor. The bytecode interpreter must
never carry x86 virtualization duties.

`processors` accepts only 1. More processors are reserved, not implemented,
and the config refuses them so the file never promises SMP by accident.

WHP is the execution backend, not the product architecture. The machine model
(`VirtualMachine`, `VmConfig`, `IBootSource`) does not depend on WHP internals.

Boot strategy: custom bootable binary images now; ordinary Linux/Windows ISOs
later. Out of scope until then: BIOS/UEFI firmware, PCI bus, SATA/AHCI/NVMe,
CD-ROM devices, GPU passthrough. The config format already reserves `disk`,
`optical` and `boot_order` so those devices do not change the file format.

A full VM (display, networking, snapshots) would need more Windows APIs:
Virtual Disk APIs, Hyper-V management APIs, DirectX/WDDM and IOMMU. None of
that exists yet. The GUI manages saved machines through `VmManager`, which
keeps all WHP calls inside `engine/`. Guest output is read from guest address
0x2000 after a run (the tiny-guest convention) until a real guest console
exists.

## Notes

- `bin/` and `obj/` are git-ignored via `.gitignore`.
- GPU-PV status: the host is Windows 11 Pro (build 26300.9818) with an Intel
  UHD Graphics 630 and an NVIDIA Quadro P1000. Prerequisites currently fail
  (UEFI virtualization disabled, Hyper-V not installed, non-elevated shell),
  so `Get-VMHostPartitionableGpu` (the Windows 11 cmdlet) has not yet reported
  any partitionable GPU. The user will enable Intel VT-x and Hyper-V, then
  re-run the elevated checks; no GPU-PV code has been written yet.
