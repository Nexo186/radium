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
- `gui/Radium.GUI.csproj`, `gui/Program.cs`, `gui/Form1.cs` — WinForms GUI:
  program dropdown (Demo, factorial, countdown, Custom...), Open Program...,
  Run button, output text box; errors are shown in the UI
- `gui/Programs/factorial.txt`, `gui/Programs/countdown.txt` — bundled examples
- `tests/Radium.Core.Tests.csproj`, `tests/Program.cs` — dependency-free C#
  test runner for the VM core (6 passing tests)
- `engine/Radium.Engine.csproj`, `engine/TinyGuest.cs`, `engine/WhpNative.cs` —
  windows-native virtualization backend on the Windows Hypervisor Platform
  (WHP, P/Invoke into `WinHvPlatform.dll`): creates a partition, maps 64 KiB of
  guest memory at GPA 0, creates one VP, loads a real-mode x86 guest at GPA
  0x1000, runs it to `int3`, and returns the message it wrote to GPA 0x2000
- `tests/Radium.Engine.Tests/` — prints PASS/FAIL for the WHP guest; prints
  SKIP when no hypervisor is present, so it never fails on a bare host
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

A full VM (disk image, display, networking, snapshots) would need more Windows
APIs: Virtual Disk APIs, Hyper-V management APIs, DirectX/WDDM and IOMMU.
None of that exists yet. The GUI is a manager for bytecode programs plus one
WHP guest entry.

## Notes

- `bin/` and `obj/` are git-ignored via `.gitignore`.
- GPU-PV status: the host is Windows 11 Pro (build 26300.9818) with an Intel
  UHD Graphics 630 and an NVIDIA Quadro P1000. Prerequisites currently fail
  (UEFI virtualization disabled, Hyper-V not installed, non-elevated shell),
  so `Get-VMHostPartitionableGpu` (the Windows 11 cmdlet) has not yet reported
  any partitionable GPU. The user will enable Intel VT-x and Hyper-V, then
  re-run the elevated checks; no GPU-PV code has been written yet.
