// The Uno sample on an iOS simulator: real fingers, keys, the element tree and VoiceOver through the XCUITest driver of
// ../maui/apple-driver, and simctl for the system's settings and clipboard.
import { execFile, execFileSync, spawn } from 'node:child_process';
import { existsSync, openSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { promisify } from 'node:util';
import { sleep, until, Unavailable } from './harness.mjs';
import { AppSocket, DriverSocket, freePort } from './socket.mjs';

const run = promisify(execFile);
const PHONE = 'KumikoUI-Uno-iPhone-27', TYPE = 'com.apple.CoreSimulator.SimDeviceType.iPhone-17-Pro';
const BUNDLE = 'com.eightbot.kumikoui.sampleapp.uno';
const XCODE = '/Applications/Xcode-27.0.0.app';
const KEYS = { ArrowUp: 'up', ArrowDown: 'down', ArrowLeft: 'left', ArrowRight: 'right', PageUp: 'pageup', PageDown: 'pagedown', F5: '\uF708', F9: '\uF70C', F13: '\uF710' };
const TYPED = { Enter: '\n', Backspace: '\b' };
const MODIFIERS = { Shift: 1 << 17, Control: 1 << 18, Alt: 1 << 19, Meta: 1 << 20 };
const SIZES = { 1: 'large', 1.5: 'extra-extra-extra-large' }; // 17 and 23 points
const KEYBOARD = 19; // XCUIElementTypeKeyboard

class Ios {
  primary = 'Touch';
  command = 'Meta';
  narrow = true;
  hintGap = true; // an accessibility hint is in VoiceOver's speech, but not in XCUITest's snapshot
  unusedKeys = ['F5', 'F9', 'F13'];
  can = new Set(['touch', 'pinch', 'keyboard', 'clipboard', 'ime', 'softKeyboard', 'theme', 'contrast', 'textSize', 'platformTree', 'cells', 'speech']);
  reasons = {
    hardwareKeys: 'Uno 7.0.65 raises no KeyDown for a hardware keyboard on iOS: its view controller hands on the keys of a TV remote only',
    mouse: 'an iPhone has no pointer, and XCUITest sends none to it',
    wheel: 'an iPhone has no pointer, and XCUITest sends none to it',
    cursor: 'an iPhone has no pointer',
    windowSize: 'the display scale of an iPhone cannot change',
    browserZoom: 'there is no browser',
    identity: 'XCUITest\'s snapshot carries no identity of an element',
    platformActions: 'XCUITest activates an element with a tap at its place, not through the accessibility API',
    announce: 'XCUITest does not hand over announcements, and the sample has no recorder for them',
    clipboardRefusal: 'the simulator\'s pasteboard takes every text',
    clipboardPermission: 'iOS asks about a paste with an alert, which clipboard.paste answers',
  };

  constructor({ out, root }) {
    this.out = out;
    this.root = root;
    this.restore = new Map();
    this.env = { ...process.env, ...(existsSync(XCODE) && { DEVELOPER_DIR: XCODE }) };
  }

  async tool(command, args, options = {}) {
    const { stdout } = await run(command, args, { timeout: 60_000, maxBuffer: 64 << 20, env: this.env, ...options });
    return stdout.trim();
  }

  simctl(...args) { return this.tool('xcrun', ['simctl', ...args], { timeout: 600_000 }); }
  driver(command, args = {}) { return this.automation.request({ command, ...args }, 90_000); }

  // ── Start and end ──

  async start() {
    const runtimes = JSON.parse(await this.simctl('list', 'runtimes', 'available', '-j')).runtimes.filter(r => r.platform === 'iOS' && parseInt(r.version) >= 27);
    if (!runtimes.length) throw new Unavailable('there is no iOS 27 simulator runtime: install it in Xcode, Settings, Components');
    const devices = Object.values(JSON.parse(await this.simctl('list', 'devices', 'available', '-j')).devices).flat();
    const found = devices.find(d => d.name === PHONE);
    this.udid = found?.udid ?? await this.simctl('create', PHONE, TYPE, runtimes.at(-1).identifier);
    if (found?.state !== 'Booted') {
      console.log(`booting the simulator ${PHONE}`);
      await this.simctl('boot', this.udid);
      this.booted = true;
    }
    await this.simctl('bootstatus', this.udid, '-b');
    const folder = join(this.root, 'samples/SampleApp.Uno/bin/Release/net10.0-ios/iossimulator-arm64');
    const app = existsSync(folder) && readdirSync(folder).find(f => f.endsWith('.app'));
    if (!app) throw new Unavailable('there is no build of the sample for the simulator: run with --build');
    await this.simctl('install', this.udid, join(folder, app));
    for (const [name, value] of [['appearance', 'light'], ['increase_contrast', 'disabled'], ['content_size', 'large']]) await this.simctl('ui', this.udid, name, value);
    await this.startDriver();
    await this.launch();
  }

  async startDriver() {
    const products = join(this.root, 'artifacts/device-tests-build/ios-driver');
    console.log('building the driver');
    await this.tool('xcodebuild', ['build-for-testing', '-quiet', '-project', join(this.root, 'eng/device-tests/maui/apple-driver/KumikoDriver.xcodeproj'),
      '-scheme', 'KumikoDriver', '-destination', `platform=iOS Simulator,id=${this.udid}`, '-derivedDataPath', products], { timeout: 900_000 });
    const built = join(products, 'Build/Products');
    const tests = readdirSync(built).filter(f => f.endsWith('.xctestrun')).map(f => join(built, f)).sort((a, b) => statSync(a).mtimeMs - statSync(b).mtimeMs).at(-1);
    const port = await freePort(), log = openSync(join(this.out ?? '.', 'driver.log'), 'w');
    this.runner = spawn('xcodebuild', ['test-without-building', '-xctestrun', tests, '-destination', `platform=iOS Simulator,id=${this.udid}`],
      { stdio: ['ignore', log, log], env: { ...this.env, TEST_RUNNER_KUMIKO_PORT: String(port), TEST_RUNNER_KUMIKO_APP: BUNDLE } });
    this.automation = new DriverSocket(port);
    await this.automation.open(300_000);
    await this.driver('voiceover-off'); // as a run that was killed may have left it
  }

  async launch() {
    const port = await freePort();
    await this.tool('xcrun', ['simctl', 'launch', '--terminate-running-process', this.udid, BUNDLE], { timeout: 120_000, env: { ...this.env, SIMCTL_CHILD_KUMIKO_DEVICE_TEST_PORT: String(port) } });
    this.socket = new AppSocket(port);
    await this.socket.open(120_000).catch(async error => { await this.saveLog('start.log'); throw error; });
  }

  async saveLog(name) {
    const log = await this.simctl('spawn', this.udid, 'log', 'show', '--last', '2m', '--predicate', 'process == "SampleApp.Uno"').catch(() => '');
    if (this.out) writeFileSync(join(this.out, name), log);
  }

  async restart() {
    this.socket?.close();
    await this.saveLog('crash.log');
    await this.launch();
  }

  async close() {
    await this.settle();
    this.socket?.close();
    await this.automation?.request({ command: 'quit' }, 20_000).catch(() => {});
    this.automation?.close();
    if (this.runner && this.runner.exitCode === null) {
      await Promise.race([new Promise(resolve => this.runner.on('exit', resolve)), sleep(30_000)]);
      this.runner.kill();
    }
    if (!this.udid) return;
    await this.simctl('terminate', this.udid, BUNDLE).catch(() => {});
    if (this.booted) await this.simctl('shutdown', this.udid).catch(() => {});
  }

  call(json) { return this.socket.call(json); }
  app(cmd, args) { return this.call(JSON.stringify({ cmd, ...args })).then(JSON.parse).then(a => { if (a.error) throw new Error(a.error); return a.ok; }); }
  screenshot(file) { return this.simctl('io', this.udid, 'screenshot', file); }

  // ── Touch ──

  /** Each finger is a list of [ms, x, y]. `before` runs while the fingers rest at the end, for as long as `restMs`. */
  async gesture(fingers, { before, restMs = 0 } = {}) {
    const end = Math.max(...fingers.map(f => f.at(-1)[0]));
    const paths = fingers.map(finger => {
      const path = [finger[0]];
      // XCTest cuts a single long move short and lifts the finger before the app has followed
      for (const [ms, x, y] of finger.slice(1)) {
        const [t0, x0, y0] = path.at(-1), count = x === x0 && y === y0 ? 1 : Math.max(1, Math.round((ms - t0) / 50));
        for (let i = 1; i <= count; i++) path.push([t0 + (ms - t0) * i / count, x0 + (x - x0) * i / count, y0 + (y - y0) * i / count]);
      }
      if (before) path.push([end + restMs, path.at(-1)[1], path.at(-1)[2]]);
      return path;
    });
    const done = this.driver('gesture', { fingers: paths });
    if (before) {
      await sleep(end + 500);
      try { await before(); } finally { await done; }
    }
    await done;
  }

  tap(x, y) { return this.gesture([[[0, x, y], [60, x, y]]]); }
  doubleTap(x, y) { return this.gesture([[[0, x, y], [40, x, y]], [[140, x, y], [180, x, y]]]); }

  touchDrag(points, { holdMs = 0, steps = 12, stepMs = 10, before } = {}) {
    stepMs = Math.max(stepMs, (holdMs ? 600 : 150) / steps); // XCTest drops a drag of a few moves
    const path = [[0, ...points[0]]];
    if (holdMs) path.push([holdMs = Math.max(holdMs, 1200), ...points[0]]); // XCTest cuts a hold short on a busy Mac
    points.slice(1).forEach((p, i) => path.push([holdMs + (i + 1) * steps * stepMs, ...p]));
    return this.gesture([path], { before, restMs: 3000 });
  }

  pinch(x, y, from, to, { dx = 0, dy = 0, before } = {}) {
    return this.gesture([-1, 1].map(side => [[0, x + side * from / 2, y], [400, x + dx + side * to / 2, y + dy], [600, x + dx + side * to / 2, y + dy]]), { before, restMs: 3000 });
  }

  // ── Keyboard, clipboard and input method ──

  async key(name, modifiers = []) {
    // A tap leaves the keyboard where it is, so that it does not raise the soft keyboard, and there is no pointer to press with
    if (!(await this.app('state')).gridHasFocus) await this.app('focusGrid');
    // These come through the system's text input, as from the on-screen keyboard: Uno leaves the keys themselves alone
    if (!modifiers.length && TYPED[name]) return this.type(TYPED[name]);
    await this.driver('key', { key: KEYS[name] ?? name.toLowerCase(), modifiers: modifiers.reduce((bits, m) => bits | MODIFIERS[m], 0) });
    // iOS asks once before an app reads what another one copied
    if (name === 'v' && modifiers.includes('Meta')) await this.driver('press', { label: 'Allow Paste', seconds: 3 });
  }

  /** A key of the hardware keyboard, Enter too, which key() types as the soft keyboard's Return. */
  async hardwareKey(name, modifiers = []) {
    // Seen on a page with a plain TextBox and no grid (Uno 7.0.65, iOS 27 simulator, XCUITest typeKey):
    if (modifiers.length) throw new Unavailable('a key typed with Shift reaches the app without it: in a plain TextBox Shift+A types "a", Shift+Tab a tab, and neither Uno nor GCKeyboard sees Shift down');
    if (name === 'Enter') throw new Unavailable('a hardware keyboard\'s Return reaches a plain TextBox neither as text nor as KeyDown (the soft keyboard\'s Return raises KeyDown Enter)');
    if (!(await this.app('state')).gridHasFocus) await this.app('focusGrid');
    await this.driver('key', { key: KEYS[name] ?? name.toLowerCase(), modifiers: modifiers.reduce((bits, m) => bits | MODIFIERS[m], 0) });
  }

  async escape() { throw new Unavailable('only a hardware keyboard has Escape, and Uno 7.0.65 raises no KeyDown for one on iOS'); }

  /** Enter ends the typing. */
  async hideKeyboard() {
    await this.key('Enter');
    await until('the soft keyboard is hidden', async () => !(await this.driver('tree')).elements.some(e => e.type === KEYBOARD));
  }

  type(text) { return this.driver('type', { text }); }
  async selectAll() {} // an edit that a finger opened selects the whole text, and no key could

  async compose(texts, commit, check) {
    for (const text of texts) {
      await this.app('ios.compose', { text });
      await check?.(text);
    }
    await this.app('ios.compose', { kind: 'commit', text: commit });
  }

  /** The Simulator app copies this pasteboard to the Mac's, which no test may touch. */
  guardClipboard() {
    try { execFileSync('pgrep', ['-x', 'Simulator']); } catch { return; }
    let sync = '';
    try { sync = execFileSync('defaults', ['read', 'com.apple.iphonesimulator', 'PasteboardAutomaticSync'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim(); } catch {}
    if (sync !== '0') throw new Unavailable('the Simulator app is open and copies this pasteboard to the Mac\'s clipboard: quit it, or turn off Edit, Automatically Sync Pasteboard');
  }

  async readClipboard() { this.guardClipboard(); return this.simctl('pbpaste', this.udid); }

  writeClipboard(text) {
    this.guardClipboard();
    return new Promise((resolve, reject) => {
      const copy = spawn('xcrun', ['simctl', 'pbcopy', this.udid], { env: this.env, stdio: ['pipe', 'ignore', 'ignore'] });
      copy.on('exit', code => code ? reject(new Error(`pbcopy ended with ${code}`)) : resolve());
      copy.stdin.end(text);
    });
  }

  softKeyboard() {
    return until('the soft keyboard is shown', async () => (await this.driver('tree')).elements.find(e => e.type === KEYBOARD)?.y);
  }

  // ── System settings ──

  async setting(name, value, normal) {
    this.restore.set(name, normal);
    await this.simctl('ui', this.udid, name, value);
  }

  setTheme(theme) { return this.setting('appearance', theme === 'dark' ? 'dark' : 'light', 'light'); }
  setContrast(on) { return this.setting('increase_contrast', on ? 'enabled' : 'disabled', 'disabled'); }
  setTextSize(scale) { return this.setting('content_size', SIZES[scale], 'large'); }

  async settle() {
    for (const [name, value] of this.restore) await this.simctl('ui', this.udid, name, value).catch(() => {});
    this.restore.clear();
  }

  // ── Accessibility ──

  async tree() {
    return (await this.driver('tree')).elements.filter(e => e.label || e.value || e.identifier).map(e => ({
      role: e.type, name: e.label, value: e.value, description: `${e.label} ${e.value}`, x: e.x, y: e.y, width: e.width, height: e.height, selected: e.selected, raw: e,
    }));
  }

  /** The simulator's own VoiceOver: read(test) moves on until it comes to an element, and returns what it says. */
  async screenReader(use) {
    try {
      // Inside: an enabling that times out may still turn VoiceOver on, and every later tap would be one of its gestures
      await this.driver('voiceover-on');
      await use(async test => {
        const said = [(await this.driver('voiceover-speech')).said];
        for (let i = 0; i < 60 && !test({ name: said.at(-1) }); i++) said.push((await this.driver('voiceover-next')).said);
        if (!test({ name: said.at(-1) })) throw new Error(`VoiceOver did not come to it; it said ${JSON.stringify(said.slice(0, 12))}`);
        return said.at(-1);
      });
    } finally {
      await this.driver('voiceover-off');
    }
  }
}

export const createDevice = options => new Ios(options);
