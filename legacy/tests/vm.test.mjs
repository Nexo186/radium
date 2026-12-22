// Tests for the Radium VM platform core (node:test).

import test from 'node:test';
import assert from 'node:assert/strict';
import { VM } from '../src/vm.js';
import { runVcpu } from '../src/vcpu.js';

test('factorial(5) computes 120', () => {
  const src = [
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
  const vm = new VM('factorial', src);
  const vcpu = vm.createVcpu();
  runVcpu(vcpu);
  assert.deepEqual(vcpu.outputs, ['120']);
});

test('countdown prints 3 then 2', () => {
  const src = [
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
  const vm = new VM('countdown', src);
  const vcpu = vm.createVcpu();
  runVcpu(vcpu);
  assert.deepEqual(vcpu.outputs, ['3', '2']);
});

test('LOAD/OUT/HALT round trip', () => {
  const vm = new VM('t', ['LOAD r0 42', 'OUT r0', 'HALT']);
  const vcpu = vm.createVcpu();
  runVcpu(vcpu);
  assert.deepEqual(vcpu.outputs, ['42']);
});

test('PUSH/POP round trip', () => {
  const vm = new VM('stack', ['LOAD r0 7', 'PUSH r0', 'LOAD r0 9', 'POP r1', 'OUT r1', 'HALT']);
  const vcpu = vm.createVcpu();
  runVcpu(vcpu);
  assert.deepEqual(vcpu.outputs, ['7']);
});

test('assembler resolves labels', () => {
  const src = ['LOAD r0 1', 'loop:', 'SUB r0 r0', 'JMP loop', 'HALT'];
  const vm = new VM('jmp', src);
  assert.ok(vm.labels.loop !== undefined);
  assert.equal(vm.code[vm.labels.loop], 0x04); // SUB opcode
  assert.equal(vm.code[vm.labels.loop + 1], 0); // dst r0
  assert.equal(vm.code[vm.labels.loop + 2], 0); // src r0
  assert.equal(vm.code[vm.labels.loop + 3], 0x07); // JMP
  assert.equal(vm.code[vm.labels.loop + 4], vm.labels.loop & 0xff);
  assert.equal(vm.code[vm.labels.loop + 5], (vm.labels.loop >>> 8) & 0xff);
});
