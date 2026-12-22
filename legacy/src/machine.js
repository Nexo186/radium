// Machine: a guest platform - owns its vCPUs and a console device.

import { ConsoleDevice } from './devices.js';

export class Machine {
  constructor(name) {
    this.name = name;
    this.vcpus = [];
    this.console = new ConsoleDevice();
  }

  addVcpu(vcpu) {
    this.vcpus.push(vcpu);
    return this;
  }

  getConsole() {
    return this.console;
  }
}
