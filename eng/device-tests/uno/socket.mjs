// The way to the app's test host on the heads that are no web page: one JSON command per line over a port of this machine.
import { createConnection, createServer } from 'node:net';
import { sleep } from './harness.mjs';

/** A port nothing listens on now. */
export const freePort = () => new Promise((resolve, reject) => {
  const server = createServer();
  server.on('error', reject);
  server.listen(0, '127.0.0.1', () => {
    const { port } = server.address();
    server.close(() => resolve(port));
  });
});

export class AppSocket {
  constructor(port, peer = 'the app') { this.port = port; this.peer = peer; }

  /** Connects, and waits until the app answers a ping. `gone` says why there is no point in waiting on. */
  async open(timeout, gone = () => null) {
    const end = Date.now() + timeout;
    for (let last = 'no answer'; ; await sleep(200)) {
      if (gone()) throw new Error(gone());
      if (Date.now() > end) throw new Error(`the app did not answer on port ${this.port} within ${timeout / 1000} s: ${last}`);
      try {
        await this.connect();
        if ((await this.call('{"cmd":"ping"}', 5000)).includes('true')) return;
      } catch (error) { last = error.message; }
      this.close();
    }
  }

  connect() {
    return new Promise((resolve, reject) => {
      this.waiting = [];
      let buffer = '';
      const socket = this.socket = createConnection({ port: this.port, host: '127.0.0.1' }, resolve);
      socket.setEncoding('utf8');
      socket.on('data', data => {
        buffer += data;
        for (let end; (end = buffer.indexOf('\n')) >= 0; buffer = buffer.slice(end + 1)) this.waiting.shift()?.resolve(buffer.slice(0, end));
      });
      const lost = error => {
        reject(error);
        for (const w of this.waiting.splice(0)) w.reject(error);
      };
      socket.on('error', lost);
      socket.on('close', () => lost(new Error(`${this.peer} closed the connection`)));
    });
  }

  call(json, timeout = 30_000) {
    if (!this.socket || this.socket.destroyed) return Promise.reject(new Error(`not connected to ${this.peer}`));
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => { reject(new Error(`${this.peer} did not answer within ${timeout / 1000} s`)); this.socket.destroy(); }, timeout);
      const done = then => value => { clearTimeout(timer); then(value); };
      this.waiting.push({ resolve: done(resolve), reject: done(reject) });
      this.socket.write(json + '\n');
    });
  }

  close() { this.socket?.destroy(); this.socket = null; }
}

/** The driver that runs on a phone (../maui/android-driver): the same lines, with its own commands. */
export class DriverSocket extends AppSocket {
  constructor(port) { super(port, 'the driver'); }

  async open(timeout) {
    const end = Date.now() + timeout;
    for (let last = 'no answer'; ; await sleep(300)) {
      try {
        await this.connect();
        await this.request({ command: 'ping' }, 5000);
        return;
      } catch (error) { last = error.message; }
      this.close();
      if (Date.now() > end) throw new Error(`the driver on the device did not answer within ${timeout / 1000} s: ${last}`);
    }
  }

  /** The driver waits for the app to take each event, so a gesture takes longer than its path while the machine is busy. */
  async request(message, timeout = 90_000) {
    if (!this.socket || this.socket.destroyed) await this.connect(); // one slow command must not fail all that follow
    const answer = JSON.parse(await this.call(JSON.stringify(message), timeout));
    if (answer.error) throw new Error(`driver, ${message.command}: ${answer.error}`);
    return answer;
  }
}
