// The Windows App SDK head: an app package, registered from the build output and started as the Start menu does.
import { Windows } from './windows.mjs';

export const createDevice = options => new class extends Windows {
  open() { return this.driver.call('activate', { app: process.env.KUMIKO_VM_APP }); }
}(options);
