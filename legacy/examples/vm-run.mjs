// Usage: node examples/vm-run.mjs <program.txt>
// Runs a single Radium VM program (one .txt file of assembly lines)
// and prints each OUT value on its own line.

import { readFileSync } from 'node:fs';
import { VM } from '../src/vm.js';
import { runVcpu } from '../src/vcpu.js';

const file = process.argv[2];
if (!file) {
  console.error('usage: node vm-run.mjs <program.txt>');
  process.exit(1);
}
const lines = readFileSync(file, 'utf8').split(/\r?\n/);
const vm = new VM('prog', lines);
const vcpu = vm.createVcpu();
runVcpu(vcpu);
for (const v of vcpu.outputs) console.log(v);
