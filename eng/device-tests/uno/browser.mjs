// The WebAssembly head in the installed Google Chrome, headless, with a profile of its own in a temporary folder, driven over the
// DevTools protocol. Headless Chrome keeps its own clipboard, so the Mac's is not touched (browser.mjs checks that).
import { spawn, execFileSync } from 'node:child_process';
import { createServer } from 'node:http';
import { createReadStream, existsSync, mkdtempSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { extname, join, normalize } from 'node:path';
import { Unavailable, sleep, until } from './harness.mjs';

const CHROME = process.env.CHROME_PATH || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript', '.css': 'text/css', '.wasm': 'application/wasm',
  '.json': 'application/json', '.png': 'image/png', '.svg': 'image/svg+xml', '.ttf': 'font/ttf', '.woff2': 'font/woff2' };
const KEYS = {
  Enter: [13, '\r'], Escape: [27], Tab: [9], Backspace: [8], Delete: [46], Space: [32, ' ', ' '], Home: [36], End: [35], PageUp: [33], PageDown: [34],
  ArrowLeft: [37], ArrowUp: [38], ArrowRight: [39], ArrowDown: [40], F2: [113], F5: [116], F9: [120], F13: [124], MediaPlayPause: [179],
};
const MODIFIERS = { Alt: 1, Control: 2, Meta: 4, Shift: 8 };
const MODIFIER_CODES = { Alt: 18, Control: 17, Meta: 91, Shift: 16 };

const pasteboardCount = () => execFileSync('osascript', ['-l', 'JavaScript', '-e',
  'ObjC.import("AppKit"); $.NSPasteboard.generalPasteboard.changeCount'], { encoding: 'utf8' }).trim();

class Session {
  constructor(url) {
    this.url = url;
    this.next = 1;
    this.waiting = new Map();
    this.listeners = new Map();
  }

  async open() {
    this.socket = new WebSocket(this.url);
    await new Promise((resolve, reject) => {
      this.socket.onopen = resolve;
      this.socket.onerror = () => reject(new Error('the DevTools connection failed'));
    });
    this.socket.onmessage = ({ data }) => {
      const message = JSON.parse(data);
      if (message.id) {
        const { resolve, reject, method } = this.waiting.get(message.id);
        this.waiting.delete(message.id);
        message.error ? reject(new Error(`${method}: ${message.error.message}`)) : resolve(message.result);
      } else this.listeners.get(message.method)?.(message.params);
    };
  }

  send(method, params = {}) {
    const id = this.next++;
    return new Promise((resolve, reject) => {
      this.waiting.set(id, { resolve, reject, method });
      this.socket.send(JSON.stringify({ id, method, params }));
    });
  }
}

class Browser {
  primary = 'Mouse';
  wheelPixelsPerNotch = 100;
  command = 'Meta';
  textSizeOnLoad = true;
  unusedKeys = ['F5', 'F9', 'F13', 'MediaPlayPause'];
  gridTextField = true; // the grid's focused input is an element of its own
  can = new Set(['mouse', 'touch', 'pinch', 'wheel', 'keyboard', 'hardwareKeys', 'ime', 'clipboard', 'contrast', 'textSize', 'theme', 'browserZoom', 'cursor', 'announce', 'platformTree', 'windowSize', 'tabOut', 'clipboardRefusal', 'clipboardPermission']);
  reasons = {
    cells: 'Uno exposes a drawn control as one element in the browser (docs/uno/verification.md): the grid is one role=grid element, checked by a11y.tree',
    speech: 'no screen reader can read headless Chrome: VoiceOver needs the Mac\'s accessibility settings, which a test run must not change',
    softKeyboard: 'a desktop browser has no on-screen keyboard',
  };

  constructor({ out, root }) {
    this.out = out;
    this.site = join(root, 'samples/SampleApp.Uno/bin/Release/net10.0-browserwasm/publish/wwwroot');
    this.console = [];
  }

  async start() {
    if (!existsSync(CHROME)) throw new Unavailable(`Google Chrome is not at ${CHROME} (set CHROME_PATH)`);
    if (!existsSync(join(this.site, 'index.html'))) throw new Unavailable(`no published site at ${this.site}: run with --build`);
    this.pasteboard = pasteboardCount();
    this.server = createServer((request, response) => {
      const path = normalize(decodeURIComponent(new URL(request.url, 'http://x').pathname));
      let file = join(this.site, path);
      if (!file.startsWith(this.site)) return response.writeHead(403).end();
      if (existsSync(file) && statSync(file).isDirectory()) file = join(file, 'index.html');
      if (!existsSync(file)) return response.writeHead(404).end();
      response.writeHead(200, { 'Content-Type': MIME[extname(file)] ?? 'application/octet-stream', 'Cache-Control': 'no-store' });
      createReadStream(file).pipe(response);
    });
    await new Promise(resolve => this.server.listen(0, '127.0.0.1', resolve));
    this.origin = `http://127.0.0.1:${this.server.address().port}`;
    await this.launch();
  }

  async launch() {
    this.profile = mkdtempSync(join(tmpdir(), 'kumiko-device-tests-chrome-'));
    this.chrome = spawn(CHROME, ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${this.profile}`, '--no-first-run',
      '--no-default-browser-check', '--disable-sync', '--disable-background-networking', '--use-mock-keychain', '--password-store=basic',
      '--window-size=1280,900', '--enable-unsafe-swiftshader', '--lang=en-US', 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
    const endpoint = await new Promise((resolve, reject) => {
      let log = '';
      const timer = setTimeout(() => reject(new Error(`Chrome did not open its DevTools port: ${log.slice(-500)}`)), 30_000);
      this.chrome.stderr.on('data', data => {
        log += data;
        const match = log.match(/DevTools listening on ws:\/\/([^/]+)\//);
        if (match) { clearTimeout(timer); resolve(match[1]); }
      });
      this.chrome.on('exit', code => { clearTimeout(timer); reject(new Error(`Chrome ended with ${code}: ${log.slice(-500)}`)); });
    });
    const pages = await (await fetch(`http://${endpoint}/json/list`)).json();
    this.page = new Session(pages.find(p => p.type === 'page').webSocketDebuggerUrl);
    await this.page.open();
    this.page.listeners.set('Runtime.consoleAPICalled', e => this.log(e.type, e.args.map(a => a.value ?? a.description).join(' ')));
    this.page.listeners.set('Runtime.exceptionThrown', e => this.log('exception', e.exceptionDetails.exception?.description ?? e.exceptionDetails.text));
    await this.page.send('Runtime.enable');
    await this.page.send('Page.enable');
    await this.page.send('Emulation.setFocusEmulationEnabled', { enabled: true });
    await this.page.send('Emulation.setDeviceMetricsOverride', { width: 1280, height: 900, deviceScaleFactor: 1, mobile: false });
    await this.refuseClipboard(false);
    await this.page.send('Page.addScriptToEvaluateOnNewDocument', { source: `globalThis.__refused = 0;
      const write = Clipboard.prototype.writeText;
      Clipboard.prototype.writeText = function (text) { return write.call(this, text).catch(e => { globalThis.__refused++; throw e; }); };` });
    await this.page.send('Page.navigate', { url: this.origin });
    await until('the app answers', async () => (await this.call('{"cmd":"ping"}')).includes('true'), 120_000);
  }

  log(kind, text) {
    this.console.push(`${kind}: ${text}`);
  }

  /** A check that turned accessibility on leaves the page to the next one as it found it: it cannot be turned off in the page. */
  async settle() {
    if (!this.accessible) return;
    this.accessible = false;
    await this.evaluate('globalThis.__old = true');
    await this.page.send('Page.reload');
    await until('the app answers again', async () => !await this.evaluate('globalThis.__old') && (await this.call('{"cmd":"ping"}')).includes('true'), 60_000);
  }

  async restart() {
    this.chrome.kill('SIGKILL');
    rmSync(this.profile, { recursive: true, force: true, maxRetries: 5 });
    await this.launch();
  }

  async close() {
    if (this.out) writeFileSync(join(this.out, 'console.log'), this.console.join('\n') + '\n');
    if (this.chrome && this.chrome.exitCode === null) {
      const ended = new Promise(resolve => this.chrome.on('exit', resolve));
      this.chrome.kill('SIGTERM');
      await Promise.race([ended, sleep(5000)]);
      this.chrome.kill('SIGKILL');
    }
    this.server?.close();
    this.server?.closeAllConnections();
    if (this.profile) rmSync(this.profile, { recursive: true, force: true, maxRetries: 5 });
  }

  /** Whether the Mac's clipboard is as it was when the run started, as far as this run goes: another app may change it meanwhile. */
  macClipboardCount() { return [this.pasteboard, pasteboardCount()]; }

  async evaluate(expression) {
    const { result, exceptionDetails } = await this.page.send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true, userGesture: true });
    if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
    return result.value;
  }

  call(json) {
    return this.evaluate(`(async () => {
      globalThis.__kumiko ??= (await globalThis.getDotnetRuntime(0).getAssemblyExports('SampleApp.Uno')).SampleApp.Uno.DeviceTests.DeviceTestBridge;
      return globalThis.__kumiko.Call(${JSON.stringify(json)});
    })()`);
  }

  async screenshot(file) {
    const { data } = await this.page.send('Page.captureScreenshot', { format: 'png' });
    writeFileSync(file, Buffer.from(data, 'base64'));
  }

  /** Lets go of what a failed check left down, and puts the pointer outside the grid. */
  async reset() {
    if (this.touching) await this.page.send('Input.dispatchTouchEvent', { type: 'touchCancel', touchPoints: [] }).catch(() => {});
    this.touching = false;
    if (this.down) await this.mouse('mouseReleased', 1279, 1, { button: 'left' });
    this.down = false;
    await this.mouse('mouseMoved', 1279, 1);
  }

  // ── Mouse ──

  mouse(type, x, y, extra = {}) { return this.page.send('Input.dispatchMouseEvent', { type, x, y, ...extra }); }

  move(x, y) { return this.mouse('mouseMoved', x, y, { buttons: this.down ? 1 : 0, button: this.down ? 'left' : 'none' }); }

  async click(x, y, { button = 'left', count = 1, modifiers = [] } = {}) {
    const bits = modifiers.reduce((sum, m) => sum | MODIFIERS[m], 0);
    await this.mouse('mouseMoved', x, y, { modifiers: bits });
    for (let i = 1; i <= count; i++) {
      await this.mouse('mousePressed', x, y, { button, clickCount: i, modifiers: bits, buttons: button === 'left' ? 1 : 2 });
      await this.mouse('mouseReleased', x, y, { button, clickCount: i, modifiers: bits });
    }
  }

  async mouseDown(x, y) {
    await this.mouse('mouseMoved', x, y);
    await this.mouse('mousePressed', x, y, { button: 'left', clickCount: 1, buttons: 1 });
    this.down = true;
  }

  async mouseUp(x, y) {
    await this.mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
    this.down = false;
  }

  async drag(x1, y1, x2, y2, { steps = 12, before } = {}) {
    await this.mouseDown(x1, y1);
    for (let i = 1; i <= steps; i++) await this.move(x1 + (x2 - x1) * i / steps, y1 + (y2 - y1) * i / steps);
    await before?.();
    await this.mouseUp(x2, y2);
  }

  async wheel(x, y, dx, dy, { modifiers = [] } = {}) {
    await this.mouse('mouseMoved', x, y);
    await this.mouse('mouseWheel', x, y, { deltaX: dx, deltaY: dy, modifiers: modifiers.reduce((sum, m) => sum | MODIFIERS[m], 0) });
  }

  // ── Touch ──

  touch(type, points) {
    this.touching = type !== 'touchEnd';
    return this.page.send('Input.dispatchTouchEvent', { type, touchPoints: points.map(([x, y], id) => ({ x, y, id, radiusX: 5, radiusY: 5 })) });
  }

  async tap(x, y) {
    await this.touch('touchStart', [[x, y]]);
    await this.touch('touchEnd', []);
  }

  async doubleTap(x, y) {
    await this.tap(x, y);
    await this.tap(x, y);
  }

  /** One finger along the points; held at the first one for holdMs, and at the last one until `before` is done. */
  async touchDrag(points, { holdMs = 0, steps = 12, stepMs = 10, before } = {}) {
    await this.touch('touchStart', [points[0]]);
    if (holdMs) await sleep(holdMs);
    for (let p = 1; p < points.length; p++)
      for (let i = 1; i <= steps; i++) {
        await this.touch('touchMove', [[0, 1].map(a => points[p - 1][a] + (points[p][a] - points[p - 1][a]) * i / steps)]);
        await sleep(stepMs);
      }
    await before?.();
    await this.touch('touchEnd', []);
  }

  /** Two fingers side by side around (x, y), from one distance to another while their middle moves by (dx, dy). */
  async pinch(x, y, from, to, { dx = 0, dy = 0, steps = 15, before } = {}) {
    const at = i => {
      const half = (from + (to - from) * i / steps) / 2, mx = x + dx * i / steps, my = y + dy * i / steps;
      return [[mx - half, my], [mx + half, my]];
    };
    await this.touch('touchStart', [at(0)[0]]);
    await this.touch('touchStart', at(0));
    for (let i = 1; i <= steps; i++) { await this.touch('touchMove', at(i)); await sleep(10); }
    await before?.();
    await this.touch('touchEnd', []);
  }

  // ── Keyboard ──

  async key(name, modifiers = []) {
    let bits = 0;
    for (const m of modifiers) {
      bits |= MODIFIERS[m];
      await this.page.send('Input.dispatchKeyEvent', { type: 'rawKeyDown', key: m, code: `${m}Left`, windowsVirtualKeyCode: MODIFIER_CODES[m], modifiers: bits });
    }
    const letter = name.length === 1;
    const [code, text, key] = KEYS[name] ?? [name.toUpperCase().charCodeAt(0), name, name];
    const base = { key: key ?? name, code: letter ? `Key${name.toUpperCase()}` : name, windowsVirtualKeyCode: code, modifiers: bits };
    const types = text && !(bits & 7);
    await this.page.send('Input.dispatchKeyEvent', { type: types ? 'keyDown' : 'rawKeyDown', ...base, ...(types && { text }),
      // What the Mac's menu does for these keys in a browser with a window
      ...(letter && (bits & 4) && { commands: { a: ['selectAll'], c: ['copy'], x: ['cut'], v: ['paste'] }[name] ?? [] }) });
    await this.page.send('Input.dispatchKeyEvent', { type: 'keyUp', ...base });
    for (const m of [...modifiers].reverse()) {
      bits &= ~MODIFIERS[m];
      await this.page.send('Input.dispatchKeyEvent', { type: 'keyUp', key: m, code: `${m}Left`, windowsVirtualKeyCode: MODIFIER_CODES[m], modifiers: bits });
    }
  }

  async type(text) {
    for (const ch of text) {
      const upper = /[A-Z]/.test(ch);
      // As a keyboard does it: a capital is a letter with Shift held. Anything that is on no plain key comes as text.
      if (!/[a-zA-Z0-9 ]/.test(ch)) { await this.page.send('Input.insertText', { text: ch }); continue; }
      const shift = { key: 'Shift', code: 'ShiftLeft', windowsVirtualKeyCode: 16 };
      const key = { key: ch, code: ch === ' ' ? 'Space' : /\d/.test(ch) ? `Digit${ch}` : `Key${ch.toUpperCase()}`, windowsVirtualKeyCode: ch.toUpperCase().charCodeAt(0), modifiers: upper ? 8 : 0 };
      if (upper) await this.page.send('Input.dispatchKeyEvent', { type: 'rawKeyDown', ...shift, modifiers: 8 });
      await this.page.send('Input.dispatchKeyEvent', { type: 'keyDown', text: ch, ...key });
      await this.page.send('Input.dispatchKeyEvent', { type: 'keyUp', ...key });
      if (upper) await this.page.send('Input.dispatchKeyEvent', { type: 'keyUp', ...shift, modifiers: 0 });
    }
  }

  selectAll() { return this.key('a', [this.command]); }

  /** An input method at work: each text replaces the one before, and the last is committed. `check` runs after each. */
  async compose(texts, commit, check) {
    for (const text of texts) {
      await this.page.send('Input.imeSetComposition', { text, selectionStart: text.length, selectionEnd: text.length });
      await check?.(text);
    }
    await this.page.send('Input.insertText', { text: commit });
  }

  // ── Clipboard (Chrome's own while it is headless) ──

  readClipboard() { return this.evaluate('navigator.clipboard.readText()'); }

  async writeClipboard(text) {
    await this.evaluate(`navigator.clipboard.writeText(${JSON.stringify(text)})`);
  }

  /** Takes the permission to write and to read the clipboard from the page, or gives it back. */
  async refuseClipboard(on) {
    if (!on) await this.page.send('Browser.grantPermissions', { origin: this.origin, permissions: ['clipboardReadWrite', 'clipboardSanitizedWrite'] });
    else for (const permission of [{ name: 'clipboard-write' }, { name: 'clipboard-write', allowWithoutSanitization: true }, { name: 'clipboard-read', allowWithoutSanitization: true }])
      await this.page.send('Browser.setPermission', { origin: this.origin, permission, setting: 'denied' });
  }

  refusedWrites() { return this.evaluate('globalThis.__refused'); }

  // ── System settings as the browser tells them ──

  async media(features) {
    this.features = { ...this.features, ...features };
    await this.page.send('Emulation.setEmulatedMedia', { features: Object.entries(this.features).map(([name, value]) => ({ name, value })) });
  }

  setTheme(theme) { return this.media({ 'prefers-color-scheme': theme ?? '' }); }

  setContrast(on) { return this.media({ 'forced-colors': on ? 'active' : 'none', 'prefers-contrast': on ? 'more' : 'no-preference' }); }

  /** Chrome's font size setting, 16 by default. */
  setTextSize(scale) { return this.page.send('Page.setFontSizes', { fontSizes: { standard: Math.round(16 * scale), fixed: Math.round(13 * scale) } }); }

  setWindowSize(width, height, scale = 1) {
    return this.page.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: scale, mobile: false });
  }

  resetWindowSize() { return this.setWindowSize(1280, 900); }

  /** The page's own zoom and whether the last wheel event was left to the browser. */
  browserZoom() { return this.evaluate('({ ratio: devicePixelRatio, pinch: visualViewport.scale, width: innerWidth })'); }

  async watchWheel() {
    await this.evaluate(`(() => { globalThis.__wheels = []; if (globalThis.__wheelWatch) return; globalThis.__wheelWatch = true;
      addEventListener('wheel', e => setTimeout(() => globalThis.__wheels.push({ ctrl: e.ctrlKey, prevented: e.defaultPrevented })), { passive: true, capture: true }); })()`);
  }

  wheels() { return this.evaluate('globalThis.__wheels'); }

  cursor() { return this.evaluate(`(() => { const e = document.querySelector('canvas') ?? document.body; let c = getComputedStyle(e).cursor; for (let p = e; p && c === 'auto'; p = p.parentElement) c = getComputedStyle(p).cursor; return [c, document.body.style.cursor, document.documentElement.style.cursor].join(' '); })()`); }

  // ── Accessibility ──

  /** What a user of assistive technology does first: Uno builds its tree after a press on this button, which only they find. */
  enableAccessibility() {
    this.accessible = true;
    return this.evaluate(`(() => { document.getElementById('uno-enable-accessibility')?.click();
      if (globalThis.__said) return; globalThis.__said = [];
      new MutationObserver(changes => {
        for (const change of changes) {
          const region = (change.target.nodeType === 1 ? change.target : change.target.parentElement)?.closest('[aria-live]');
          const text = region?.textContent.trim();
          if (text && globalThis.__said.at(-1) !== text) globalThis.__said.push(text);
        }
      }).observe(document.documentElement, { subtree: true, childList: true, characterData: true }); })()`);
  }

  /** What the live regions said since the last call. */
  async announcements() {
    if (!this.accessible) {
      await this.enableAccessibility();
      await until('the page says that its accessibility is on', () => this.evaluate('globalThis.__said.some(x => /enabled/i.test(x))'), 3000).catch(() => {});
      await this.evaluate('void globalThis.__said.splice(0)');
    }
    return this.evaluate('globalThis.__said.splice(0)');
  }

  async tree() {
    await this.enableAccessibility();
    const { nodes } = await this.page.send('Accessibility.getFullAXTree');
    return nodes.filter(n => !n.ignored).map(n => ({
      id: n.nodeId, role: n.role?.value, name: n.name?.value ?? '', description: n.description?.value ?? '', value: n.value?.value,
      focused: !!n.properties?.find(p => p.name === 'focused')?.value.value, live: n.properties?.find(p => p.name === 'live')?.value.value,
    }));
  }
}

export const createDevice = options => new Browser(options);
