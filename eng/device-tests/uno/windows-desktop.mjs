// The Skia desktop head on Windows (Uno's Win32 host).
import { WORK, Windows } from './windows.mjs';

const folder = `${WORK}\\src\\samples\\SampleApp.Uno\\bin\\Release\\net10.0-desktop`;

export const createDevice = options => new class extends Windows {
  open() {
    return this.driver.call('start', { file: `${folder}\\SampleApp.Uno.exe`, cwd: folder, log: `${process.env.KUMIKO_VM_OUT}\\app.log` });
  }
}(options);
