// The Uno sample on an Android emulator: real touch, mouse and keys, the system's clipboard and accessibility tree, a test input
// method and TalkBack, all through the instrumentation of ../maui/android-driver.
import { execFile, spawn } from 'node:child_process';
import { existsSync, openSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { join } from 'node:path';
import { promisify } from 'node:util';
import { EmulatorTouch } from './emulator-touch.mjs';
import { sleep, until, Unavailable } from './harness.mjs';
import { AppSocket, DriverSocket, freePort } from './socket.mjs';

const run = promisify(execFile);
const AVD = 'KumikoUI-Uno-Android';
const PACKAGE = 'com.eightbot.kumikoui.sampleapp.uno';
const DRIVER = 'com.kumikoui.devicetests';
const IME = `${DRIVER}/.TestIme`;
const READER = 'com.google.android.marvin.talkback';
const TALKBACK = `${READER}/com.google.android.marvin.talkback.TalkBackService`;
const APP_PORT = 47811; // what the app listens on when nothing tells it another one
const KEYS = { ArrowUp: 19, ArrowDown: 20, ArrowLeft: 21, ArrowRight: 22, Enter: 66, Tab: 61, Escape: 111, Space: 62, F2: 132, F5: 135, F9: 139, F12: 142, MediaPlayPause: 85, Calculator: 210, Delete: 112, Backspace: 67,
  Home: 122, End: 123, PageUp: 92, PageDown: 93 };
for (let i = 0; i < 26; i++) KEYS[String.fromCharCode(97 + i)] = 29 + i;
const MODIFIERS = { Shift: 0x41, Alt: 0x12, Control: 0x3000, Meta: 0x30000 };
const ACTIONS = { activate: 0x10, focus: 0x40 };

class Android {
  primary = 'Touch';
  command = 'Control';
  narrow = true;
  unusedKeys = ['F5', 'F9', 'F12', 'MediaPlayPause']; // not Calculator: the system takes it to open a calculator, and no app gets it
  wheelPixelsPerNotch = 100;
  can = new Set(['touch', 'pinch', 'mouse', 'keyboard', 'hardwareKeys', 'clipboard', 'ime', 'softKeyboard', 'theme', 'textSize',
    'platformTree', 'cells', 'identity', 'platformActions', 'announce', 'speech']);
  reasons = {
    wheel: 'Uno 7.0.65 raises no PointerWheelChanged on Android: its pointer source drops ACTION_SCROLL as an unsupported event',
    contrast: 'Android has no high-contrast setting that an app can read',
    cursor: 'the grid sets no pointer shape that the system would tell about on Android',
    windowSize: 'a change of the display density restarts the app\'s activity on Android, so there is no running page to look at',
    browserZoom: 'there is no browser',
    clipboardRefusal: 'Android takes every text that the app in front puts on the clipboard',
    clipboardPermission: 'an Android app in front needs no permission for the clipboard',
  };

  constructor({ out, root }) {
    this.out = out;
    this.root = root;
    this.sdk = process.env.ANDROID_HOME || join(homedir(), 'Library/Android/sdk');
    this.adbPath = [join(this.sdk, 'platform-tools/adb'), '/opt/homebrew/bin/adb'].find(existsSync);
    this.restore = [];
  }

  // ── Tools ──

  async adb(args, { timeout = 60_000, ...options } = {}) {
    const { stdout } = await run(this.adbPath, ['-s', this.serial, ...args], { timeout, maxBuffer: 64 << 20, ...options });
    return typeof stdout === 'string' ? stdout.trim() : stdout;
  }

  shell(command, options) { return this.adb(['shell', command], options); }
  quietly(command) { return this.shell(command).catch(() => ''); }

  /** Changes a setting of the emulator, which close() takes back. */
  async setting(command, undo) {
    if (!this.restore.includes(undo)) this.restore.push(undo);
    await this.shell(command);
  }

  driver(command, args = {}) { return this.automation.request({ command, ...args }); }

  // ── Start and end ──

  async start() {
    if (!this.adbPath) throw new Unavailable(`adb was not found in ${this.sdk}: set ANDROID_HOME`);
    await this.startEmulator();
    const apk = this.apk();
    // The last build, also without --build: what is installed may be another checkout's build of the same package
    if (apk) {
      await this.adb(['install', '-r', '-t', apk], { timeout: 300_000 })
        .catch(async () => { await this.adb(['uninstall', PACKAGE]).catch(() => {}); await this.adb(['install', '-t', apk], { timeout: 300_000 }); });
    }
    if (!(await this.shell(`pm list packages ${PACKAGE}`)).includes(PACKAGE)) throw new Unavailable('the sample is not installed on the emulator: run with --build');
    await this.shell('settings put global stay_on_while_plugged_in 7; svc power stayon true; input keyevent WAKEUP; wm dismiss-keyguard');
    await this.quietly('ime reset; cmd uimode night no; settings put system font_scale 1.0; settings delete secure enabled_accessibility_services');
    // On a busy machine the system says that one of its own apps is not responding, in a dialog over the sample that takes
    // the touches meant for it: the emulator shows none, and closes one that is open
    await this.setting('settings put global hide_error_dialogs 1', 'settings put global hide_error_dialogs 0');
    await this.quietly('am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS');
    await this.startDriver();
    this.touchscreen = new EmulatorTouch(Number(this.serial.split('-')[1]) + 3000);
    await this.launch();
  }

  apk() {
    const folder = join(this.root, 'samples/SampleApp.Uno/bin/Release/net10.0-android');
    const name = existsSync(folder) && readdirSync(folder).find(f => f.endsWith('-Signed.apk'));
    return name ? join(folder, name) : null;
  }

  async startEmulator() {
    const { stdout } = await run(this.adbPath, ['devices']);
    for (const [, serial] of stdout.matchAll(/^(emulator-\d+)\tdevice$/gm)) {
      const name = (await run(this.adbPath, ['-s', serial, 'emu', 'avd', 'name']).catch(() => ({ stdout: '' }))).stdout.split(/\r?\n/)[0].trim();
      if (name === AVD) { this.serial = serial; return; }
    }
    const emulator = join(this.sdk, 'emulator/emulator');
    if (!existsSync(emulator)) throw new Unavailable(`the Android emulator was not found at ${emulator}`);
    if (!existsSync(join(homedir(), `.android/avd/${AVD}.ini`)))
      throw new Unavailable(`there is no emulator ${AVD}: avdmanager create avd -n ${AVD} -k "system-images;android-35;google_apis_playstore;arm64-v8a" -d pixel_7`);
    const port = [...Array(40).keys()].map(i => 5680 - 2 * i).find(p => !stdout.includes(`emulator-${p}`));
    const log = openSync(join(this.out ?? '.', 'emulator.log'), 'w');
    console.log(`starting the emulator ${AVD} on port ${port}`);
    this.emulator = spawn(emulator, ['-avd', AVD, '-port', String(port), '-no-window', '-no-audio', '-no-snapshot', '-no-boot-anim', '-gpu', 'host', '-grpc', String(port + 3000)],
      { stdio: ['ignore', log, log] });
    this.serial = `emulator-${port}`;
    await until('the emulator has booted', async () => {
      return this.emulator.exitCode !== null || await this.quietly('getprop sys.boot_completed') === '1';
    }, 900_000); // a cold start takes a minute on an idle machine, and more than six on a very busy one
    if (this.emulator.exitCode !== null) throw new Error('the emulator ended, see emulator.log');
  }

  async startDriver() {
    const source = join(this.root, 'eng/device-tests/maui/android-driver'), apk = join(this.root, 'artifacts/device-tests-build/driver.apk');
    const newest = Math.max(...readdirSync(source, { recursive: true }).map(f => statSync(join(source, f)).mtimeMs));
    if (!existsSync(apk) || statSync(apk).mtimeMs < newest) {
      await run('mkdir', ['-p', join(this.root, 'artifacts/device-tests-build')]);
      await run(join(source, 'build.sh'), [this.sdk, apk], { timeout: 300_000 });
    }
    await this.shell(`am force-stop ${DRIVER}`);
    await this.adb(['install', '-r', '-t', '-g', apk], { timeout: 120_000 })
      .catch(async () => { await this.adb(['uninstall', DRIVER]).catch(() => {}); await this.adb(['install', '-t', '-g', apk], { timeout: 120_000 }); });
    const log = openSync(join(this.out ?? '.', 'driver.log'), 'w');
    this.instrumentation = spawn(this.adbPath, ['-s', this.serial, 'shell', 'am', 'instrument', '-w', `${DRIVER}/.Driver`], { stdio: ['ignore', log, log] });
    this.driverPort = await freePort();
    await this.adb(['forward', `tcp:${this.driverPort}`, 'localabstract:kumiko-driver']);
    this.automation = new DriverSocket(this.driverPort);
    await this.automation.open(60_000);
  }

  async launch() {
    await this.shell(`am force-stop ${PACKAGE}`);
    await this.adb(['logcat', '-c']).catch(() => {});
    const activity = (await this.shell(`cmd package resolve-activity --brief ${PACKAGE}`)).split('\n').at(-1).trim();
    await this.shell(`am start -n ${activity}`);
    const port = this.appPort = await freePort();
    await this.adb(['forward', `tcp:${port}`, `tcp:${APP_PORT}`]);
    this.socket = new AppSocket(port);
    // A slow start is waited for, as a busy machine needs minutes for it; an app that ended is not, so that a crash is told apart.
    let pid = (await this.quietly(`pidof ${PACKAGE}`)).split(/\s+/)[0], ended = null, starting = true;
    const watch = (async () => {
      for (; starting && !ended; await sleep(2000)) {
        const now = await this.adb(['shell', `pidof ${PACKAGE} || echo none`]).then(text => text.trim(), () => pid);
        // The app may run more than one process: only the one that started it ending counts
        if (!pid) pid = now === 'none' ? '' : now.split(/\s+/)[0];
        else if (!now.split(/\s+/).includes(pid)) ended = `the app ended while it started (process ${pid}, now ${now}), see start.log`;
      }
    })();
    await this.socket.open(600_000, () => ended).catch(async error => { await this.saveLog('start.log'); throw error; }).finally(() => { starting = false; });
    await watch;
    // On a very busy machine one adb call can take longer than its limit: asked again until it answers
    const density = await until('the emulator tells its density', async () => (await this.quietly('wm density')).match(/(\d+)\s*$/)?.[1], 300_000);
    this.density = Number(density) / 160;
  }

  async restart() {
    this.socket?.close();
    await this.saveLog('crash.log');
    await this.launch();
  }

  async saveLog(name) {
    const log = await this.adb(['logcat', '-d', '-t', '1500']).catch(() => '');
    if (this.out) writeFileSync(join(this.out, name), log);
  }

  async close() {
    for (const undo of this.restore.reverse()) await this.quietly(undo);
    this.socket?.close();
    await this.automation?.request({ command: 'quit' }).catch(() => {});
    this.automation?.close();
    this.touchscreen?.close();
    if (!this.serial) return;
    for (const port of [this.driverPort, this.appPort]) if (port) await this.adb(['forward', '--remove', `tcp:${port}`]).catch(() => {});
    await this.quietly(`am force-stop ${PACKAGE}; am force-stop ${DRIVER}`);
    if (!this.emulator) return;
    const ended = new Promise(resolve => this.emulator.on('exit', resolve));
    await this.adb(['emu', 'kill']).catch(() => {});
    await Promise.race([ended, sleep(60_000)]);
    this.emulator.kill('SIGKILL');
  }

  call(json) { return this.socket.call(json); }

  async screenshot(file) {
    const { stdout } = await run(this.adbPath, ['-s', this.serial, 'exec-out', 'screencap', '-p'], { encoding: 'buffer', maxBuffer: 64 << 20, timeout: 30_000 });
    writeFileSync(file, stdout);
  }

  /** A tap leaves the keyboard where it is, so that it does not raise the soft keyboard; a press with the mouse gives it to the grid. */
  prepare(check) { this.primary = check.needs?.includes('hardwareKeys') ? 'Mouse' : 'Touch'; }

  async reset() {
    if (this.hovering) { // the system takes an exit only from a pointer that hovers, which it does not after a click
      await this.mouse('move', 1, 1);
      await this.mouse('exit', 1, 1);
    }
    this.hovering = false;
  }

  // ── Touch ──

  /**
   * Each finger is a list of [ms, x, y]; all go down and lift together. On the emulator's own touchscreen: the instrumentation waits
   * until the app has taken each event, which makes a gesture many times longer while the grid scrolls.
   */
  gesture(fingers, { before } = {}) {
    return this.touchscreen.gesture(fingers.map(f => f.map(([ms, x, y]) => [ms, x * this.density, y * this.density])), before);
  }

  tap(x, y) { return this.gesture([[[0, x, y], [60, x, y]]]); }

  async doubleTap(x, y) {
    await this.tap(x, y);
    await sleep(60);
    await this.tap(x, y);
  }

  touchDrag(points, { holdMs = 0, steps = 12, stepMs = 10, before } = {}) {
    const path = [[0, ...points[0]]];
    if (holdMs) path.push([holdMs, ...points[0]]);
    points.slice(1).forEach((p, i) => path.push([holdMs + (i + 1) * steps * stepMs, ...p]));
    return this.gesture([path], { before });
  }

  pinch(x, y, from, to, { dx = 0, dy = 0, before } = {}) {
    return this.gesture([-1, 1].map(side =>
      [[0, x + side * from / 2, y], [100, x + side * from / 2, y], [700, x + dx + side * to / 2, y + dy], [900, x + dx + side * to / 2, y + dy]]), { before });
  }

  // ── Mouse ──

  mouse(kind, x, y, { modifiers = [], notches = 0 } = {}) {
    this.hovering = true;
    return this.driver('mouse', { kind, x: x * this.density, y: y * this.density, meta: meta(modifiers), notches });
  }

  /** The first event only enters the window. */
  async move(x, y) {
    if (!this.hovering) await this.mouse('move', x, y);
    await this.mouse('move', x, y);
  }

  async click(x, y, { button = 'left', count = 1, modifiers = [] } = {}) {
    if (button !== 'left') throw new Unavailable('the driver of the emulator has no right mouse button');
    for (let i = 0; i < count; i++) await this.mouse('click', x, y, { modifiers });
  }

  async wheel(x, y, dx, dy, { modifiers = [] } = {}) {
    if (dx) throw new Unavailable('the driver of the emulator has no sideways wheel');
    await this.mouse('move', x, y);
    await this.mouse('wheel', x, y, { modifiers, notches: -dy / this.wheelPixelsPerNotch });
  }

  // ── Keyboard, clipboard and input method ──

  key(name, modifiers = []) { return this.driver('key', { code: KEYS[name] ?? KEYS[name.toLowerCase()], meta: meta(modifiers) }); }
  type(text) { return this.shell(`input text '${text.replaceAll(' ', '%s').replaceAll("'", "'\\''")}'`); }
  selectAll() { return this.key('a', ['Control']); }

  async testKeyboard() {
    if (await this.shell('settings get secure default_input_method') !== IME) {
      const before = await this.shell('settings get secure default_input_method');
      await this.setting(`ime enable ${IME}; ime set ${IME}`, `ime set ${before}; ime disable ${IME}`);
    }
    await until('the test input method runs', async () => (await this.driver('ime')).running, 20_000);
  }

  // Chosen before the edit: Uno loses the marks of a composition when the keyboard changes during one
  prepareIme() { return this.testKeyboard(); }

  async compose(texts, commit, check) {
    await this.testKeyboard();
    await until('the input method is connected to the editor', async () => (await this.driver('ime')).editing, 10_000);
    for (const text of texts) {
      await this.driver('ime', { action: 'compose', text });
      await check?.(text);
    }
    await this.driver('ime', { action: 'commit', text: commit });
  }

  /** Puts the system's own keyboard back after a check that composed. */
  async settle() {
    const undo = this.restore.findIndex(command => command.includes(IME));
    if (undo >= 0) await this.quietly(this.restore.splice(undo, 1)[0]);
  }

  // Only the package of the current input method may read the clipboard while another app is in front
  async readClipboard() { await this.testKeyboard(); return (await this.driver('clipboard')).text; }
  async writeClipboard(text) { await this.testKeyboard(); await this.driver('clipboard', { set: text }); }

  async keyboardShown() {
    // Its window still takes presses while it slides away
    return /mInputShown=true/.test(await this.shell('dumpsys input_method')) || /isOnScreen=true/.test(await this.shell('dumpsys window InputMethod'));
  }

  /** Escape hides the on-screen keyboard first, which keeps the key. */
  async hideKeyboard() {
    if (!await this.keyboardShown()) return;
    await this.key('Escape');
    await until('the soft keyboard is hidden', async () => !await this.keyboardShown());
  }

  async escape() { await this.hideKeyboard(); await this.key('Escape'); }

  /** Waits for the system's keyboard, and returns its top edge. */
  softKeyboard() {
    return until('the soft keyboard is shown', async () => {
      const text = await this.shell('dumpsys window InputMethod');
      const region = text.match(/touchable region=SkRegion\(\((\d+),(\d+),(\d+),(\d+)\)/);
      return /isOnScreen=true|mHasSurface=true/.test(text) && region && Number(region[2]) / this.density;
    });
  }

  // ── System settings ──

  setTheme(theme) { return this.setting(`cmd uimode night ${theme === 'dark' ? 'yes' : 'no'}`, 'cmd uimode night no'); }
  setTextSize(scale) { return this.setting(`settings put system font_scale ${scale}`, 'settings put system font_scale 1.0'); }

  // ── Accessibility ──

  async tree() {
    const { nodes } = await this.driver('tree', { package: PACKAGE });
    return nodes.filter(n => n.visible).map(n => ({
      id: n.id, parent: n.parent, depth: n.depth, role: n.role ?? n.class, name: n.text ?? n.description ?? '', value: n.state ?? '',
      description: [n.description, n.state, n.hint, n.tooltip].filter(Boolean).join(' '), focused: n.focused, readerFocus: n.readerFocus, editable: n.editable,
      x: n.bounds[0] / this.density, y: n.bounds[1] / this.density, width: (n.bounds[2] - n.bounds[0]) / this.density, height: (n.bounds[3] - n.bounds[1]) / this.density,
      actions: n.actions, raw: n,
    }));
  }

  async perform(test, action) {
    const node = (await this.tree()).find(test);
    if (!node) throw new Error('no such element in the platform tree');
    const { done } = await this.driver('act', { id: node.id, action: ACTIONS[action] });
    if (!done) throw new Error(`the element '${node.name}' refused the action ${action}`);
  }

  async announcements() {
    const { events } = await this.driver('events', { clear: true });
    return events.filter(e => e.type === 'TYPE_ANNOUNCEMENT' && e.text).map(e => e.text);
  }

  /** Runs TalkBack with the test speech engine, which keeps what is said as text, around `use(read)`: read(test) moves its focus and returns what it says. */
  async screenReader(use) {
    if (!(await this.shell(`pm list packages ${READER}`)).includes(READER)) throw new Unavailable('TalkBack is not on this system image');
    const exploring = async () => await this.shell('settings get secure touch_exploration_enabled') === '1';
    const off = 'settings put secure accessibility_enabled 0; settings delete secure enabled_accessibility_services; settings delete secure tts_default_synth';
    await this.setting(`settings put secure tts_default_synth ${DRIVER}; pm grant ${READER} android.permission.POST_NOTIFICATIONS; `
      + `settings put secure enabled_accessibility_services ${TALKBACK}; settings put secure accessibility_enabled 1`, off);
    const spoken = async () => {
      let before;
      return until('TalkBack has said something', async () => {
        const said = (await this.driver('speech')).spoken.join(' ');
        const complete = said && said === before;
        before = said;
        await sleep(700);
        return complete && said;
      }, 30_000);
    };
    try {
      await until('TalkBack runs', exploring, 60_000);
      await spoken(); // that it is on, and what it finds first
      await use(async test => {
        await this.driver('speech', { clear: true });
        await this.perform(test, 'focus');
        return spoken();
      });
    } finally {
      await this.shell(off);
      await until('TalkBack stops', async () => !await exploring(), 30_000);
    }
  }
}

const meta = names => names.reduce((bits, name) => bits | MODIFIERS[name], 0);

export const createDevice = options => new Android(options);
