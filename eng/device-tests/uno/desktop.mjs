// The Skia desktop head on macOS. desktop/hooks.m is loaded into the app and gives its window events, so the app runs unseen: the
// Mac's pointer, focus, clipboard and settings are not used.
import { spawn } from 'node:child_process';
import { existsSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { Unavailable, sleep, until } from './harness.mjs';
import { AppSocket, freePort } from './socket.mjs';

// The US layout's key codes
const CODES = Object.fromEntries([...'asdfghzxcv'].map((c, i) => [c, i]));
Object.assign(CODES, { b: 11, q: 12, w: 13, e: 14, r: 15, y: 16, t: 17, 1: 18, 2: 19, 3: 20, 4: 21, 6: 22, 5: 23, 9: 25, 7: 26, 8: 28, 0: 29, o: 31, u: 32, i: 34, p: 35,
  l: 37, j: 38, k: 40, n: 45, m: 46, ' ': 49 });
const KEYS = {
  Enter: { code: 36, text: '\r' }, Tab: { code: 48, text: '\t' }, Space: { code: 49, text: ' ' }, Backspace: { code: 51, text: '\x7f' }, Escape: { code: 53, text: '\x1b' },
  ArrowLeft: { code: 123, function: 0xF702 }, ArrowRight: { code: 124, function: 0xF703 }, ArrowDown: { code: 125, function: 0xF701 }, ArrowUp: { code: 126, function: 0xF700 },
  Home: { code: 115, function: 0xF729 }, End: { code: 119, function: 0xF72B }, PageUp: { code: 116, function: 0xF72C }, PageDown: { code: 121, function: 0xF72D },
  Delete: { code: 117, function: 0xF728 }, F2: { code: 120, function: 0xF705 }, F5: { code: 96, function: 0xF708 }, F9: { code: 101, function: 0xF70C }, F13: { code: 105, function: 0xF710 },
};
const MODIFIERS = { Shift: [56, 1 << 17], Control: [59, 1 << 18], Alt: [58, 1 << 19], Meta: [55, 1 << 20] };

class Desktop {
  primary = 'Mouse';
  wheelPixelsPerNotch = 100;
  command = 'Meta';
  gridRole = 'AXTable';
  unusedKeys = ['F5', 'F9', 'F13'];
  can = new Set(['mouse', 'touch', 'pinch', 'wheel', 'keyboard', 'hardwareKeys', 'ime', 'clipboard', 'contrast', 'textSize', 'theme', 'cursor', 'announce', 'platformTree', 'tabOut', 'clipboardRefusal']);
  reasons = {
    cells: 'Uno exposes a drawn control as one element on macOS (docs/uno/verification.md): the grid is one element, checked by a11y.tree',
    speech: 'VoiceOver can only be turned on in the Mac\'s own settings, which a test run must not change',
    clipboardPermission: 'a Mac app needs no permission for its clipboard',
    softKeyboard: 'the Mac has no on-screen keyboard',
    browserZoom: 'there is no browser',
    windowSize: 'the display scale of a window is that of the Mac\'s display, which a test run must not change',
  };

  constructor({ out, root }) {
    this.out = out;
    this.app = join(root, 'samples/SampleApp.Uno/bin/Release/net10.0-desktop/SampleApp.Uno');
    this.hooks = join(root, 'artifacts/device-tests/uno-desktop-hooks.dylib');
    this.log = '';
    this.held = 0;
  }

  async start() {
    if (process.platform !== 'darwin') throw new Unavailable('this target drives the macOS window; the Linux and Windows heads have no driver yet');
    if (!existsSync(this.app)) throw new Unavailable(`no app at ${this.app}: run with --build`);
    await this.launch();
  }

  async launch() {
    const port = await freePort();
    this.process = spawn(this.app, [], { stdio: ['ignore', 'pipe', 'pipe'],
      env: { ...process.env, DYLD_INSERT_LIBRARIES: this.hooks, KUMIKO_DEVICE_TEST_HOOKS: this.hooks, KUMIKO_DEVICE_TEST_PORT: String(port) } });
    for (const stream of [this.process.stdout, this.process.stderr]) stream.on('data', data => { this.log += data; });
    this.socket = new AppSocket(port);
    await this.socket.open(60_000, () => this.process.exitCode !== null && `the app ended with ${this.process.exitCode}: ${this.log.slice(-800)}`);
    await this.resetWindowSize();
    const info = await this.mac('info');
    if (info.frontmost || info.visible) throw new Error('the app came to the front: the hooks are not in effect');
  }

  /** Uno's macOS tree loses its root once a text box is added to a window that is already shown, so these checks start with a new app. */
  async prepare(check) {
    if (check.needs?.includes('platformTree')) await this.restart();
  }

  async restart() {
    await this.stop();
    await this.launch();
  }

  async stop() {
    this.socket?.close();
    if (!this.process || this.process.exitCode !== null) return;
    const ended = new Promise(resolve => this.process.on('exit', resolve));
    this.process.kill('SIGTERM');
    await Promise.race([ended, sleep(3000)]);
    this.process.kill('SIGKILL');
  }

  async close() {
    await this.stop();
    if (this.out) writeFileSync(join(this.out, 'app.log'), this.log);
  }

  call(json) { return this.socket.call(json); }

  async send(cmd, args = {}) {
    const answer = JSON.parse(await this.call(JSON.stringify({ cmd, ...args })));
    if (answer.error || answer.ok?.error) throw new Error(`${cmd}: ${answer.error ?? answer.ok.error}`);
    return answer.ok;
  }

  mac(cmd, args) { return this.send(`mac.${cmd}`, args); }

  async screenshot(file) {
    await this.send('screenshot');
    const png = await until('the window is drawn into an image', () => this.send('screenshotDone'));
    writeFileSync(file, Buffer.from(png, 'base64'));
  }

  async reset() {
    if (this.fingers) await this.touch(this.fingers, 'up').catch(() => {});
    if (this.down) await this.mouse('up', 1, 1, 1);
    this.down = false;
    if (this.held) await this.modifiers([]);
    await this.mouse('move', 1, 1);
  }

  // ── Mouse ──

  mouse(type, x, y, clicks = 0) { return this.mac('mouse', { type, x, y, clicks }); }

  move(x, y) { return this.mouse(this.down ? 'drag' : 'move', x, y); }

  async click(x, y, { button = 'left', count = 1, modifiers = [] } = {}) {
    await this.modifiers(modifiers);
    await this.mouse('move', x, y);
    for (let i = 1; i <= count; i++) {
      await this.mouse(button === 'left' ? 'down' : 'rightDown', x, y, i);
      await this.mouse(button === 'left' ? 'up' : 'rightUp', x, y, i);
    }
    await this.modifiers([]);
  }

  async drag(x1, y1, x2, y2, { steps = 12, before } = {}) {
    await this.mouse('move', x1, y1);
    await this.mouse('down', x1, y1, 1);
    this.down = true;
    for (let i = 1; i <= steps; i++) await this.move(x1 + (x2 - x1) * i / steps, y1 + (y2 - y1) * i / steps);
    await before?.();
    await this.mouse('up', x2, y2, 1);
    this.down = false;
  }

  /** dx and dy as a page scrolls: positive shows what is further right and down. */
  async wheel(x, y, dx, dy, { modifiers = [] } = {}) {
    await this.modifiers(modifiers);
    await this.mouse('move', x, y);
    await this.mac('wheel', { x, y, dx: -dx, dy: -dy });
    await this.modifiers([]);
  }

  // ── Touch: Uno's input injector ──

  async touch(points, phase) {
    this.fingers = phase === 'up' ? null : points;
    await this.send('touch', { points: points.map(([x, y], i) => ({ id: i + 1, x: Math.round(x), y: Math.round(y), phase })) });
  }

  async tap(x, y) {
    await this.touch([[x, y]], 'down');
    await this.touch([[x, y]], 'up');
  }

  async doubleTap(x, y) {
    await this.tap(x, y);
    await this.tap(x, y);
  }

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

  async pinch(x, y, from, to, { dx = 0, dy = 0, steps = 15, before } = {}) {
    const at = i => {
      const half = (from + (to - from) * i / steps) / 2, mx = x + dx * i / steps, my = y + dy * i / steps;
      return [[mx - half, my], [mx + half, my]];
    };
    await this.touch(at(0), 'down');
    for (let i = 1; i <= steps; i++) { await this.touch(at(i), 'move'); await sleep(10); }
    await before?.();
    await this.touch(at(steps), 'up');
  }

  // ── Keyboard ──

  async modifiers(names) {
    let flags = this.held;
    for (const [name, [code, flag]] of Object.entries(MODIFIERS)) {
      const want = names.includes(name), has = (flags & flag) !== 0;
      if (want === has) continue;
      flags ^= flag;
      await this.mac('modifiers', { code, flags });
      this.held = flags;
    }
  }

  async key(name, modifiers = []) {
    await this.modifiers(modifiers);
    await this.mac('key', KEYS[name] ?? { code: CODES[name], text: name });
    await this.modifiers([]);
  }

  async type(text) {
    for (const ch of text) {
      const code = CODES[ch.toLowerCase()];
      if (code === undefined) { await this.mac('compose', { text: ch, commit: true }); continue; }
      const upper = ch !== ch.toLowerCase();
      if (upper) await this.modifiers(['Shift']);
      await this.mac('key', { code, text: ch, plain: ch });
      if (upper) await this.modifiers([]);
    }
  }

  selectAll() { return this.key('a', ['Meta']); }

  async compose(texts, commit, check) {
    for (const text of texts) {
      await this.mac('compose', { text });
      await check?.(text);
    }
    await this.mac('compose', { text: commit, commit: true });
  }

  // ── Clipboard: the app's own pasteboard, through the same system service ──

  readClipboard() { return this.mac('readClipboard'); }
  /** The app's pasteboard answers that it did not take the text, as it does when another app has taken it over. */
  refuseClipboard(on) { return this.mac('refuseClipboard', { on }); }
  refusedWrites() { return this.mac('refusedWrites'); }
  writeClipboard(text) { return this.mac('writeClipboard', { text }); }

  // ── System settings, for this process ──

  setTheme(theme) { return this.mac('appearance', { name: theme ?? '' }); }
  setContrast(on) { return this.mac('contrast', { on }); }
  setTextSize(scale) { return this.mac('textSize', { category: scale > 1 ? 'UICTContentSizeCategoryAccessibilityM' : '' }); }
  resetWindowSize() { return this.mac('resize', { width: 1280, height: 900 }); }
  cursor() { return this.mac('cursor'); }

  // ── Accessibility ──

  async tree() { return (await this.mac('tree')).filter(n => n.element); }
  async announcements() { return (await this.mac('said')).map(x => x.text); }
}

export const createDevice = options => new Desktop(options);
