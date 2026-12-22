// Demo: two machines on the Radium platform.
// 1. factorial(5) via a loop, output via OUT
// 2. countdown 3, 2 via loops and OUT

import { VMM } from '../src/vmm.js';
import { VM } from '../src/vm.js';

const factorialSrc = [
  'LOAD r0 5',
  'LOAD r1 1',
  'LOAD r2 1',
  'loop:',
  'CMP r0 r2',
  'JZ end',
  'MUL r1 r0',
  'SUB r0 r2',
  'JMP loop',
  'end:',
  'OUT r1',
  'HALT',
];

const countdownSrc = [
  'LOAD r0 3',
  'LOAD r1 1',
  'loop:',
  'OUT r0',
  'SUB r0 r1',
  'CMP r0 r1',
  'JZ end',
  'JMP loop',
  'end:',
  'HALT',
];

const vmm = new VMM();

const factMachine = vmm.createMachine('factorial');
const factVM = new VM('factorial', factorialSrc);
factMachine.addVcpu(factVM.createVcpu());

const cdMachine = vmm.createMachine('countdown');
const cdVM = new VM('countdown', countdownSrc);
cdMachine.addVcpu(cdVM.createVcpu());

vmm.runAll();

for (const m of vmm.listMachines()) {
  for (const v of m.vcpus) {
    console.log(`${m.name}: ${v.outputs.join(', ')}`);
  }
}
