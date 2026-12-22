// VM: assembled bytecode plus helpers to create VCPUs bound to it.

import { assemble } from './asm.js';
import { VCPU } from './vcpu.js';

export class VM {
  constructor(name, lines) {
    const asm = assemble(lines);
    this.name = name;
    this.code = asm.code;
    this.labels = asm.labels;
  }

  createVcpu() {
    return new VCPU(this);
  }
}
