// VMM: creates and manages machines, runs all vCPUs to completion.

import { Machine } from './machine.js';
import { runVcpu } from './vcpu.js';

export class VMM {
  constructor() {
    this.machines = new Map();
  }

  createMachine(name) {
    const m = new Machine(name);
    this.machines.set(name, m);
    return m;
  }

  getMachine(name) {
    return this.machines.get(name);
  }

  listMachines() {
    return [...this.machines.values()];
  }

  runAll() {
    for (const m of this.listMachines()) {
      for (const v of m.vcpus) {
        runVcpu(v);
      }
    }
  }
}
