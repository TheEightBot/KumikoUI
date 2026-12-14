// The way from Node to the driver in the virtual machine: see vm.py, which started it, and driver/Program.cs.
import { appendFileSync, existsSync, readFileSync, renameSync, unlinkSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

/** Somebody else uses the virtual machine: nothing more may be sent, so the run ends here, and not as a passed one. vm.py cleans up. */
function inUse(reason) {
  const result = { scenario: 'harness', name: 'nobody else uses the virtual machine', status: 'failed', detail: `${reason}. The checks from here on did not run`, seconds: 0 };
  appendFileSync(process.env.DT_RESULTS, JSON.stringify(result) + '\n');
  console.log(`FAILED      [harness] ${result.detail}`);
  process.exit(1);
}

export class Mailbox {
  constructor(folder) {
    this.folder = folder;
    this.number = Number(readFileSync(join(folder, 'count'), 'utf8'));
    this.last = Promise.resolve();
    // The driver ends by itself when nothing comes for 90 s
    this.timer = setInterval(() => this.call('ping').catch(() => {}), 15_000);
    this.timer.unref();
  }

  /** Sends one command, after those before it, and returns its answer. */
  call(cmd, args = {}, timeout = 60_000) {
    const answer = this.last.then(() => this.send(cmd, args, timeout));
    this.last = answer.catch(() => {});
    return answer;
  }

  async send(cmd, args, timeout) {
    if (this.lost) throw this.lost;
    const path = join(this.folder, String(++this.number));
    writeFileSync(`${path}.part`, JSON.stringify({ cmd, ...args }));
    writeFileSync(join(this.folder, 'count'), String(this.number));
    renameSync(`${path}.part`, `${path}.req`);
    const end = Date.now() + timeout;
    while (!existsSync(`${path}.res`)) {
      if (existsSync(join(this.folder, 'failed'))) throw this.lost = new Error(`the driver ended: ${readFileSync(join(this.folder, 'failed'), 'utf8').slice(0, 1500)}`);
      if (Date.now() > end) throw this.lost = new Error(`the driver did not answer '${cmd}' within ${timeout / 1000} s`);
      await sleep(1);
    }
    const reply = JSON.parse(readFileSync(`${path}.res`, 'utf8'));
    for (const end of ['req', 'res']) unlinkSync(`${path}.${end}`);
    if ('error' in reply) {
      if (reply.kind === 'in-use') inUse(reply.error);
      throw new Error(`${cmd}: ${reply.error}`);
    }
    return reply.ok;
  }

  close() { clearInterval(this.timer); }
}
