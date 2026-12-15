// Fingers on the touchscreen of an Android emulator, through the emulator's own gRPC service (sendTouch of
// emulator_controller.proto). What UiAutomation injects carries the device id -1, and Uno forms the id of a pointer from the finger and
// the device id: -1 gives every finger the same one, so two injected fingers are one to the app. The touchscreen has an id of its own.
import { connect } from 'node:http2';
import { sleep } from './harness.mjs';

const FRAME = 16;

const varint = value => {
  const bytes = [];
  for (let rest = BigInt(Math.max(0, Math.round(value))); ; rest >>= 7n) {
    if (rest < 128n) return [...bytes, Number(rest)];
    bytes.push(Number(rest & 127n) | 128);
  }
};
const field = (number, value) => [number << 3, ...varint(value)];

/** TouchEvent { repeated Touch touches = 1; } with Touch { x = 1; y = 2; identifier = 3; pressure = 4; touch_major = 5; touch_minor = 6; } */
const touchEvent = touches => touches.flatMap(({ x, y, id, pressure }) => {
  const touch = [...field(1, x), ...field(2, y), ...field(3, id), ...field(4, pressure), ...field(5, 8), ...field(6, 8)];
  return [1 << 3 | 2, ...varint(touch.length), ...touch];
});

export class EmulatorTouch {
  constructor(port) { this.port = port; }

  open() {
    if (this.session && !this.session.closed && !this.session.destroyed) return;
    this.session = connect(`http://127.0.0.1:${this.port}`);
    this.session.on('error', error => { this.error = error; });
  }

  close() { this.session?.destroy(); }

  send(touches) {
    this.open();
    const message = Buffer.from(touchEvent(touches)), head = Buffer.alloc(5);
    head.writeUInt32BE(message.length, 1);
    return new Promise((resolve, reject) => {
      const request = this.session.request({ ':method': 'POST', ':path': '/android.emulation.control.EmulatorController/sendTouch', 'content-type': 'application/grpc', te: 'trailers' });
      const done = headers => { if (headers['grpc-status'] !== undefined && headers['grpc-status'] !== '0') reject(new Error(`the emulator refused the touch: ${decodeURIComponent(headers['grpc-message'] ?? headers['grpc-status'])}`)); };
      request.on('response', done);
      request.on('trailers', done);
      request.on('error', reject);
      request.on('end', resolve);
      request.setTimeout(10_000, () => { request.close(); reject(new Error('the emulator took no touch within 10 s')); });
      request.resume();
      request.end(Buffer.concat([head, message]));
    });
  }

  /** Each finger is a list of [ms, x, y] in screen pixels; all go down and lift together. `before` runs while they rest at the end. */
  async gesture(fingers, before) {
    const at = (path, t) => {
      const i = path.findIndex(([ms]) => ms >= t);
      if (i <= 0) return (i === 0 ? path[0] : path.at(-1)).slice(1);
      const [t0, x0, y0] = path[i - 1], [t1, x1, y1] = path[i], part = (t - t0) / (t1 - t0);
      return [x0 + (x1 - x0) * part, y0 + (y1 - y0) * part];
    };
    const frame = (t, pressure) => this.send(fingers.map((path, id) => { const [x, y] = at(path, t); return { x, y, id, pressure }; }));
    const end = Math.max(...fingers.map(path => path.at(-1)[0])), started = Date.now();
    try {
      // On a busy Mac the finger falls behind instead of jumping: the grid would take the jump for the start of the drag
      for (let t = 0; t < end; t = Math.min(Date.now() - started, t + 2 * FRAME)) {
        await frame(t, 1024);
        await sleep(FRAME);
      }
      await frame(end, 1024);
      await before?.();
    } finally {
      await frame(end, 0);
    }
  }
}
