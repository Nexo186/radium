// Radium VM assembler.
// Programs are lists of instruction lines. Supported forms:
//   HALT
//   LOAD r0 5
//   MOV r0 r1
//   ADD r0 r1
//   SUB r0 r1
//   MUL r0 r1
//   CMP r0 r1
//   JMP loop
//   JZ loop
//   JNZ loop
//   PUSH r0
//   POP r0
//   OUT r0
// Labels are declared on their own line, e.g. "loop:".

export const OP = {
  HALT: 0x00,
  LOAD: 0x01,
  MOV: 0x02,
  ADD: 0x03,
  SUB: 0x04,
  MUL: 0x05,
  CMP: 0x06,
  JMP: 0x07,
  JZ: 0x08,
  JNZ: 0x09,
  PUSH: 0x0A,
  POP: 0x0B,
  OUT: 0x0C,
};

// Byte size of each instruction form (opcode + operands).
const SIZES = {
  HALT: 1,
  LOAD: 6,
  MOV: 3,
  ADD: 3,
  SUB: 3,
  MUL: 3,
  CMP: 3,
  JMP: 3,
  JZ: 3,
  JNZ: 3,
  PUSH: 2,
  POP: 2,
  OUT: 2,
};

function isReg(tok) {
  return /^r(\d{1,2})$/.test(tok);
}

function regIndex(tok, ctx) {
  if (!isReg(tok)) {
    throw new Error(`${ctx}: expected register like r0, got '${tok}'`);
  }
  const n = parseInt(tok.slice(1), 10);
  if (n < 0 || n > 15) {
    throw new Error(`${ctx}: register index out of range: ${tok}`);
  }
  return n;
}

function resolveTarget(tok, labels) {
  if (/^\d+$/.test(tok)) return parseInt(tok, 10);
  if (Object.prototype.hasOwnProperty.call(labels, tok)) return labels[tok];
  throw new Error(`unknown label '${tok}'`);
}

export function assemble(lines) {
  const labels = {};
  const parsed = [];
  let offset = 0;
  for (let i = 0; i < lines.length; i++) {
    const raw = String(lines[i]).trim();
    if (!raw || raw.startsWith('#')) continue;
    const lab = /^([A-Za-z_]\w*):$/.exec(raw);
    if (lab) {
      labels[lab[1]] = offset;
      continue;
    }
    const tokens = raw.split(/\s+/);
    const op = tokens[0].toUpperCase();
    if (!Object.prototype.hasOwnProperty.call(SIZES, op)) {
      throw new Error(`line ${i + 1}: unknown opcode '${tokens[0]}'`);
    }
    parsed.push({ op, args: tokens.slice(1), line: i + 1 });
    offset += SIZES[op];
  }
  const code = [];
  for (const rec of parsed) encodeInstr(rec, labels, code);
  return { code: Uint8Array.from(code), labels };
}

function encodeInstr(rec, labels, out) {
  const t = rec.args;
  switch (rec.op) {
    case 'HALT':
      out.push(OP.HALT);
      return;
    case 'LOAD': {
      if (t.length !== 2) throw new Error(`line ${rec.line}: LOAD expects 'LOAD r0 imm'`);
      const dst = regIndex(t[0], `line ${rec.line}`);
      const imm = Number(t[1]);
      if (!Number.isFinite(imm) || !Number.isInteger(imm) || imm < -0x80000000 || imm > 0x7fffffff) {
        throw new Error(`line ${rec.line}: bad immediate '${t[1]}'`);
      }
      out.push(OP.LOAD, dst);
      let v = imm | 0;
      out.push(v & 0xff, (v >>> 8) & 0xff, (v >>> 16) & 0xff, (v >>> 24) & 0xff);
      return;
    }
    case 'MOV':
    case 'ADD':
    case 'SUB':
    case 'MUL':
    case 'CMP': {
      if (t.length !== 2 || !isReg(t[0]) || !isReg(t[1])) {
        throw new Error(`line ${rec.line}: ${rec.op} expects two registers, e.g. '${rec.op} r0 r1'`);
      }
      out.push(OP[rec.op], regIndex(t[0], `line ${rec.line}`), regIndex(t[1], `line ${rec.line}`));
      return;
    }
    case 'JMP':
    case 'JZ':
    case 'JNZ': {
      if (t.length !== 1) throw new Error(`line ${rec.line}: ${rec.op} expects one target`);
      const target = resolveTarget(t[0], labels);
      out.push(OP[rec.op], target & 0xff, (target >>> 8) & 0xff);
      return;
    }
    case 'PUSH':
    case 'POP':
    case 'OUT': {
      if (t.length !== 1 || !isReg(t[0])) {
        throw new Error(`line ${rec.line}: ${rec.op} expects one register`);
      }
      out.push(OP[rec.op], regIndex(t[0], `line ${rec.line}`));
      return;
    }
  }
}
