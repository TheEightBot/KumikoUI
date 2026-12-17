// Runs the shared scenarios (scenarios.mjs) on one Uno head: node run.mjs <target>. Started by ../targets/uno-*.sh, which set the
// variables of ../README.md. Node only, no packages.
import { appendFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { checks } from './scenarios.mjs';
import { Harness, Unavailable, Skipped, Aborted } from './harness.mjs';

const target = process.argv[2];
const head = target.replace(/^uno-/, '');
const out = process.env.DT_OUT;
const filter = (process.env.DT_FILTER || '').toLowerCase();

function report(scenario, name, status, detail, seconds) {
  appendFileSync(process.env.DT_RESULTS, JSON.stringify({ scenario, name, status, detail, seconds }) + '\n');
  console.log(`${status.toUpperCase().padEnd(12)}[${scenario}] ${name}${status === 'passed' ? '' : ': ' + detail.split('\n')[0]}`);
}

const withTimeout = (promise, ms, what) => {
  let timer;
  return Promise.race([promise, new Promise((_, reject) => {
    timer = setTimeout(() => reject(new Error(`${what} took longer than ${ms / 1000} s`)), ms);
  })]).finally(() => clearTimeout(timer));
};

const selected = checks.filter(c => !filter || `${c.scenario} ${c.name}`.toLowerCase().includes(filter));
if (selected.length === 0) process.exit(0);

const { createDevice } = await import(`./${head}.mjs`);
let device;
for (const signal of ['SIGTERM', 'SIGINT']) process.on(signal, async () => {
  await device?.close().catch(() => {});
  process.exit(130);
});

try {
  device = createDevice({ out, root: process.env.DT_ROOT });
  await withTimeout(device.start(), 600_000, 'starting the app');
} catch (error) {
  if (error instanceof Unavailable) for (const c of selected) report(c.scenario, c.name, 'unavailable', error.message, 0);
  else report('harness', 'the app starts', 'failed', String(error.stack ?? error), 0);
  await device?.close().catch(() => {});
  process.exit(error instanceof Unavailable ? 0 : 1);
}

let lost = 0;
for (const check of selected) {
  const missing = (check.needs ?? []).find(need => !device.can.has(need));
  const reason = missing && (device.reasons[missing] ?? `this head has no ${missing}`);
  if (reason) {
    report(check.scenario, check.name, 'unavailable', reason, 0);
    continue;
  }
  const harness = new Harness(device);
  const started = Date.now();
  const seconds = () => Math.round((Date.now() - started) / 100) / 10;
  try {
    await device.prepare?.(check);
    await withTimeout(check.run(harness), check.timeout ?? 60_000, 'the check');
    report(check.scenario, check.name, 'passed', '', seconds());
    lost = 0;
  } catch (error) {
    if (error instanceof Unavailable) report(check.scenario, check.name, 'unavailable', error.message, seconds());
    else if (error instanceof Skipped) report(check.scenario, check.name, 'skipped', error.message, seconds());
    else {
      report(check.scenario, check.name, 'failed', error instanceof Aborted ? error.message : String(error.stack ?? error), seconds());
      const file = join(out, `${check.scenario}-${check.name.replace(/\W+/g, '-').slice(0, 60)}`);
      await withTimeout(device.screenshot(`${file}.png`), 15_000, 'the screenshot').catch(e => console.log(`no screenshot: ${e.message}`));
      const state = await withTimeout(harness.state(), 15_000, 'reading the state').catch(() => null);
      if (state) writeFileSync(`${file}.json`, JSON.stringify(state, null, 1));
      // An app that no longer answers would fail every check that follows for the same reason: start it again, twice at most
      if (!state) {
        if (++lost > 2) {
          report('harness', 'the app stays alive', 'failed', 'the app stopped answering three times', 0);
          break;
        }
        console.log('the app does not answer: starting it again');
        await withTimeout(device.restart(), 300_000, 'starting the app again').catch(e => console.log(e.message));
      }
    }
  } finally {
    for (const undo of [...harness.undo.reverse(), () => device.settle?.()]) await withTimeout(Promise.resolve(undo()), 60_000, 'cleaning up').catch(e => console.log(`cleanup: ${e.message}`));
  }
}
await device.close().catch(e => console.log(`close: ${e.message}`));
process.exit(0);
