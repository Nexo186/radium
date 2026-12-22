// ConsoleDevice: the simplest device - writes text to stdout.

export class ConsoleDevice {
  write(text) {
    process.stdout.write(String(text) + '\n');
  }
}
