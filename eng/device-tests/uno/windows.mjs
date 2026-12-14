// The two Windows heads of the Uno sample, in a virtual machine: input through the system's own queue (SendInput, InjectTouchInput),
// accessibility through a client of UI Automation, settings as Settings changes them. ../windows/vm.py prepares the machine and starts
// this; ../windows/driver is what acts there.
import { join } from 'node:path';
import { Unavailable, sleep, until } from './harness.mjs';
import { Mailbox } from '../windows/mailbox.mjs';

export const WORK = process.env.KUMIKO_VM_WORK;
const PORT = 47811;

export class Windows {
  primary = 'Mouse';
  wheelPixelsPerNotch = 100;
  command = 'Control';
  gridRole = 'DataGrid';
  can = new Set(['mouse', 'touch', 'pinch', 'wheel', 'keyboard', 'hardwareKeys', 'contrast', 'textSize', 'theme', 'cursor', 'announce', 'platformTree', 'tabOut',
    'cells', 'identity', 'platformActions']);
  reasons = {
    speech: 'see the Windows check of the same scenario',
    softKeyboard: 'the touch keyboard of Windows shows only on a device without a keyboard, which the virtual machine is not',
    browserZoom: 'there is no browser',
    windowSize: 'the display scale belongs to the user of the virtual machine; every check here runs at its 200%, and a live change was walked by hand (docs/uno/verification.md, note 37)',
    ime: 'no input method that composes is installed in the virtual machine, and injected keys leave the Japanese one in direct input (docs/uno/verification.md, note 37)',
    clipboard: 'the virtual machine shares its clipboard with the Mac (Parallels: shared clipboard mode on), so a copy in it would replace what the user of the Mac has copied',
  };

  constructor({ out }) {
    this.out = out;
    this.held = [];
    if (process.env.KUMIKO_VM_CLIPBOARD === 'own') this.can.add('clipboard');
  }

  async start() {
    if (process.env.KUMIKO_VM_MISSING) throw new Unavailable(process.env.KUMIKO_VM_MISSING);
    this.driver = new Mailbox(process.env.KUMIKO_VM_MAILBOX);
    await this.driver.call('begin');
    await this.launch();
  }

  async launch() {
    this.pid = await this.open();
    await until('the app answers', async () => JSON.parse(await this.call('{"cmd":"ping"}')).ok === true, 90_000);
    await until('the app has a window', () => this.driver.call('attach', { pid: this.pid }), 30_000);
    await this.driver.call('resize', { width: 1280, height: 900 });
    if (!await this.driver.call('front')) throw new Error('the app did not come to the front');
    this.listening = false;
  }

  async restart() {
    await this.driver.call('stop', { pid: this.pid }).catch(() => {});
    await this.launch();
  }

  async close() {
    if (!this.driver) return;
    await this.driver.call('release').catch(() => {});
    await this.driver.call('stop', { pid: this.pid }).catch(() => {});
    this.driver.close();
  }

  /** After each check: no listener stays, because a listening client changes what the grid tells. */
  async settle() {
    if (this.listening) await this.listen('off');
  }

  call(json) { return this.driver.call('line', { port: PORT, text: json }); }

  screenshot(file) { return this.driver.call('screenshot', { path: process.env.KUMIKO_VM_OUT + file.slice(this.out.length).replaceAll('/', '\\') }); }

  async reset() {
    await this.driver.call('release');
    this.held = [];
    this.down = false;
    await this.driver.call('move', { x: 1, y: 1 });
  }

  // ── Mouse ──

  move(x, y) { return this.driver.call('move', { x, y }); }

  async click(x, y, { button = 'left', count = 1, modifiers = [] } = {}) {
    await this.modifiers(modifiers);
    await this.move(x, y);
    for (let i = 0; i < count; i++) {
      await this.driver.call('button', { right: button !== 'left', down: true });
      await this.driver.call('button', { right: button !== 'left', down: false });
    }
    await this.modifiers([]);
  }

  async drag(x1, y1, x2, y2, { steps = 12, before } = {}) {
    await this.move(x1, y1);
    await this.driver.call('button', { down: true });
    for (let i = 1; i <= steps; i++) {
      await this.move(x1 + (x2 - x1) * i / steps, y1 + (y2 - y1) * i / steps);
      await sleep(10);
    }
    await before?.();
    await this.driver.call('button', { down: false });
  }

  /** dx and dy as a page scrolls: positive shows what is further right and down. */
  async wheel(x, y, dx, dy, { modifiers = [] } = {}) {
    await this.modifiers(modifiers);
    await this.move(x, y);
    if (dy) await this.driver.call('wheel', { delta: Math.round(-dy / this.wheelPixelsPerNotch * 120) });
    if (dx) await this.driver.call('wheel', { delta: Math.round(dx / this.wheelPixelsPerNotch * 120), horizontal: true });
    await this.modifiers([]);
  }

  // ── Touch ──

  touch(points, phase) { return this.driver.call('touch', { points, phase }); }

  async tap(x, y) { await this.driver.call('gesture', { fingers: [[[0, x, y], [40, x, y]]] }); }

  async doubleTap(x, y) { await this.driver.call('gesture', { fingers: [[[0, x, y], [40, x, y]], [[120, x, y], [160, x, y]]] }); }

  async touchDrag(points, { holdMs = 0, steps = 12, stepMs = 10, before } = {}) {
    await this.touch([points[0]], 'down');
    if (holdMs) await sleep(holdMs);
    for (let p = 1; p < points.length; p++)
      for (let i = 1; i <= steps; i++) {
        await this.touch([[0, 1].map(a => points[p - 1][a] + (points[p][a] - points[p - 1][a]) * i / steps)], 'move');
        await sleep(stepMs);
      }
    await before?.();
    await this.touch([points.at(-1)], 'up');
  }

  async pinch(x, y, from, to, { dx = 0, dy = 0, steps = 25, before } = {}) {
    const at = i => {
      const half = (from + (to - from) * i / steps) / 2, mx = x + dx * i / steps, my = y + dy * i / steps;
      return [[mx - half, my], [mx + half, my]];
    };
    await this.touch(at(0), 'down');
    for (let i = 1; i <= steps; i++) { await this.touch(at(i), 'move'); await sleep(10); }
    await sleep(200); // at rest before the fingers lift, so that nothing is thrown
    await before?.();
    await this.touch(at(steps), 'up');
  }

  // ── Keyboard ──

  async modifiers(names) {
    const keys = { Shift: 'shift', Control: 'ctrl', Alt: 'alt' };
    for (const name of this.held.filter(n => !names.includes(n))) await this.driver.call('key-up', { key: keys[name] });
    for (const name of names.filter(n => !this.held.includes(n))) await this.driver.call('key-down', { key: keys[name] });
    this.held = names;
  }

  async key(name, modifiers = []) {
    await this.modifiers(modifiers);
    await this.driver.call('key', { key: name.replace(/^Arrow/, '') });
    await this.modifiers([]);
  }

  type(text) { return this.driver.call('type', { text }); }

  selectAll() { return this.key('a', ['Control']); }

  // ── Clipboard: only of a virtual machine that keeps it to itself ──

  readClipboard() { return this.driver.call('clipboard'); }
  writeClipboard(text) { return this.driver.call('clipboard', { text }); }

  // ── System settings: the driver restores what was there, also after a run that was cut off ──

  setTheme(theme) { return theme ? this.driver.call('set', { name: 'theme', value: theme === 'light' ? '1' : '0' }) : this.driver.call('restore', { name: 'theme' }); }
  setContrast(on) { return on ? this.driver.call('set', { name: 'contrast', value: 'on' }) : this.driver.call('restore', { name: 'contrast' }); }
  setTextSize(scale) { return scale > 1 ? this.driver.call('set', { name: 'text-scale', value: String(Math.round(scale * 100)) }) : this.driver.call('restore', { name: 'text-scale' }); }
  cursor() { return this.driver.call('cursor'); }

  // ── Accessibility ──

  async tree(inside) {
    const nodes = await this.driver.call('tree', { inside });
    return nodes.map(n => ({ ...n, description: n.help }));
  }

  act(node, action, args = {}) { return this.driver.call('act', { id: node.id, action, ...args }); }

  async perform(test, action) {
    const node = (await this.tree()).find(test);
    if (!node) throw new Error('no such element');
    await this.act(node, action === 'activate' ? 'invoke' : action);
  }

  /** To 'announcements' alone, or to 'all' that a screen reader follows; 'off' ends it. */
  async listen(to) {
    await this.driver.call('listen', { to });
    this.listening = to !== 'off';
    await this.driver.call('events', { clear: true });
  }

  events(clear = false) { return this.driver.call('events', { clear }); }

  /** What the app asked the platform to announce since the last call. The first call starts listening. */
  async announcements() {
    if (!this.listening) {
      await this.listen('announcements');
      return [];
    }
    return (await this.events(true)).filter(e => e.type === 'notification').map(e => e.text);
  }
}

