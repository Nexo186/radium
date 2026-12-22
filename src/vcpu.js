// VCPU: state and interpreter for one VM.

function readS32(code, pos) {
  return code[pos] | (code[pos + 1] << 8) | (code[pos + 2] << 16) | (code[pos + 3] << 24);
}

export class VCPU {
  constructor(vm) {
    this.vm = vm;
    this.regs = new Array(16).fill(0);
    this.pc = 0;
    this.zf = false; // zero flag, set by CMP
    this.stack = [];
    this.running = true;
    this.onOut = null;
    this.outputs = [];
  }

  step() {
    const code = this.vm.code;
    if (this.pc < 0 || this.pc >= code.length) {
      throw new Error(`VCPU ran off the end of the program (pc=${this.pc})`);
    }
    const op = code[this.pc++];
    switch (op) {
      case 0x00: // HALT
        this.running = false;
        return;
      case 0x01: { // LOAD dst, imm32
        if (this.pc + 5 > code.length) throw new Error('truncated LOAD');
        const dst = code[this.pc++];
        const imm = readS32(code, this.pc);
        this.pc += 4;
        this.regs[dst] = imm;
        return;
      }
      case 0x02: { // MOV dst, src
        if (this.pc + 2 > code.length) throw new Error('truncated MOV');
        const dst = code[this.pc++];
        const src = code[this.pc++];
        this.regs[dst] = this.regs[src];
        return;
      }
      case 0x03: { // ADD dst, src
        if (this.pc + 2 > code.length) throw new Error('truncated ADD');
        const dst = code[this.pc++];
        const src = code[this.pc++];
        this.regs[dst] = this.regs[dst] + this.regs[src];
        return;
      }
      case 0x04: { // SUB dst, src
        if (this.pc + 2 > code.length) throw new Error('truncated SUB');
        const dst = code[this.pc++];
        const src = code[this.pc++];
        this.regs[dst] = this.regs[dst] - this.regs[src];
        return;
      }
      case 0x05: { // MUL dst, src
        if (this.pc + 2 > code.length) throw new Error('truncated MUL');
        const dst = code[this.pc++];
        const src = code[this.pc++];
        this.regs[dst] = this.regs[dst] * this.regs[src];
        return;
      }
      case 0x06: { // CMP dst, src (sets zf when equal)
        if (this.pc + 2 > code.length) throw new Error('truncated CMP');
        const dst = code[this.pc++];
        const src = code[this.pc++];
        this.zf = this.regs[dst] === this.regs[src];
        return;
      }
      case 0x07: // JMP target
      case 0x08: // JZ target
      case 0x09: { // JNZ target
        if (this.pc + 2 > code.length) throw new Error('truncated jump');
        const target = code[this.pc] | (code[this.pc + 1] << 8);
        this.pc += 2;
        const take = op === 0x07 ? true : op === 0x08 ? this.zf : !this.zf;
        if (take) this.pc = target;
        return;
      }
      case 0x0A: { // PUSH r
        if (this.pc + 1 > code.length) throw new Error('truncated PUSH');
        const r = code[this.pc++];
        this.stack.push(this.regs[r]);
        return;
      }
      case 0x0B: { // POP r
        if (this.pc + 1 > code.length) throw new Error('truncated POP');
        const r = code[this.pc++];
        if (this.stack.length === 0) throw new Error('POP on empty stack');
        this.regs[r] = this.stack.pop();
        return;
      }
      case 0x0C: { // OUT r
        if (this.pc + 1 > code.length) throw new Error('truncated OUT');
        const r = code[this.pc++];
        if (this.onOut) this.onOut(this.regs[r]);
        return;
      }
      default:
        throw new Error(`unknown opcode 0x${op.toString(16)} at pc ${this.pc - 1}`);
    }
  }
}

// Run a VCPU until HALT. Collects values passed to OUT into vcpu.outputs.
export function runVcpu(vcpu) {
  const outputs = [];
  vcpu.onOut = (v) => outputs.push(String(v));
  while (vcpu.running) {
    vcpu.step();
  }
  vcpu.outputs = outputs;
  return outputs;
}
