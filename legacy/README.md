# Radium legacy (Node.js VM)

This is the original Node.js bytecode VM, moved here from the project root.
The WinForms GUI in `../gui` no longer depends on it — see `../core` for the
pure C# VM core that replaced it.

Run from the repository root:

```
node legacy/examples/demo.mjs
node legacy/examples/vm-run.mjs legacy/examples/factorial.txt
node --test legacy/tests/vm.test.mjs
```
