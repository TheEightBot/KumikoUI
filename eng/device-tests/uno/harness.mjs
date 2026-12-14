// What a scenario works with: the app's answers (samples/SampleApp.Uno/DeviceTests), waits with a time limit, and assertions.
import { isDeepStrictEqual } from 'node:util';

/** The check cannot run here. */
export class Unavailable extends Error {}
/** The check does not apply to this device. */
export class Skipped extends Error {}
/** An assertion failed; its message says it all. */
export class Aborted extends Error {}

export const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

/** Waits until fn gives something true, and returns it. The last answer is part of the failure. */
export async function until(what, fn, timeout = 10_000) {
  const end = Date.now() + timeout;
  let last, error;
  for (;;) {
    try {
      last = await fn();
      error = null;
      if (last) return last;
    } catch (e) {
      error = e;
    }
    if (Date.now() > end) throw new Aborted(`not within ${timeout / 1000} s: ${what}${error ? ` (${error.message})` : ''}`);
    await sleep(50);
  }
}

export class Harness {
  constructor(device) {
    this.device = device;
    this.undo = [];
  }

  async app(cmd, args = {}) {
    const answer = JSON.parse(await this.device.call(JSON.stringify({ cmd, ...args })));
    if (answer.error) throw new Error(`${cmd}: ${answer.error}`);
    return answer.ok;
  }

  state() { return this.app('state'); }
  nodes() { return this.app('nodes'); }
  drawn() { return this.app('drawn'); }
  set(options) { return this.app('set', { options: strings(options) }); }
  values(column, from = 0, count = 10) { return this.app('values', { column, from, count }); }

  /** Shows a new grid, and waits until it is drawn and nothing moves. */
  async scene({ source = 'items', rows = 100, columns, focus = true, ...options } = {}) {
    await this.device.reset?.();
    await this.app('scene', { source, rows, ...(columns && { columns }), options: strings(options) });
    await until('the grid is drawn', async () => {
      const s = await this.state();
      return s.rendered && s.width > 0 && !s.busy;
    });
    await this.app('events');
  }

  /** Waits until the state satisfies the test; a failure shows the parts of the state named. */
  async wait(what, test, keys = [], timeout) {
    let last;
    try {
      return await until(what, async () => test(last = await this.state()) && last, timeout);
    } catch (e) {
      throw new Aborted(`${e.message}${last && keys.length ? `; ${keys.map(k => `${k}=${JSON.stringify(last[k])}`).join(', ')}` : ''}`);
    }
  }

  /** Waits for an event of the grid; returns it. */
  async event(name, test = () => true, timeout) {
    this.seen ??= [];
    return until(`event ${name}; seen: ${this.seen.map(e => e.event).join(', ')}`, async () => {
      this.seen.push(...await this.app('events'));
      return this.seen.find(e => e.event === name && test(e));
    }, timeout);
  }

  async events(name) {
    this.seen ??= [];
    this.seen.push(...await this.app('events'));
    return this.seen.filter(e => !name || e.event === name);
  }

  async forget() {
    await this.app('events');
    this.seen = [];
  }

  /** The place of a cell that is on screen. */
  async cell(row, column) {
    return until(`cell ${column} of row ${row} is on screen`, () => this.app('cell', { row, column }));
  }

  async region(region, { row = -2, column = '', device = this.device.primary } = {}) {
    return until(`${region} ${column} is on screen`, () => this.app('region', { region, row, column, device }));
  }

  hasRegion(region, { row = -2, column = '', device = this.device.primary } = {}) {
    return this.app('region', { region, row, column, device });
  }

  /** An element of the grid by role and name. */
  async node(role, name, test = () => true) {
    const same = typeof name === 'string' ? n => n.name === name : n => name.test(n.name);
    return until(`an element ${role} ${name}`, async () => (await this.nodes()).find(n => n.role === role && same(n) && test(n) && n.width > 0));
  }

  header(name) { return this.node('ColumnHeader', new RegExp(`^${name}\\b`)); }

  /** Waits until the grid stopped moving: two equal states in a row. */
  async still(timeout = 10_000) {
    let before;
    return until('the grid is at rest', async () => {
      const s = await this.state();
      const same = !s.busy && before && before.offsetX === s.offsetX && before.offsetY === s.offsetY && before.zoom === s.zoom && before.rows === s.rows;
      before = s;
      return same && s;
    }, timeout);
  }

  // Acts as the user of this device does: a finger where there is one, else the mouse

  press(at) { return this.device.primary === 'Touch' ? this.device.tap(at.cx, at.cy) : this.device.click(at.cx, at.cy); }

  /** A press after which the grid has the keyboard, which a finger does not give it. */
  pressForKeys(at) { return this.device.can.has('mouse') ? this.device.click(at.cx, at.cy) : this.press(at); }

  async doublePress(at) {
    if (this.device.primary === 'Touch') return this.device.doubleTap(at.cx, at.cy);
    return this.device.click(at.cx, at.cy, { count: 2 });
  }

  drag(from, to, options) {
    return this.device.primary === 'Touch'
      ? this.device.touchDrag([[from.cx, from.cy], [to.cx, to.cy]], options)
      : this.device.drag(from.cx, from.cy, to.cx, to.cy, options);
  }

  /** Drags a header: a finger has to hold it first, or the drag scrolls the columns (#288). */
  dragHeader(from, to) { return this.drag(from, to, { steps: 20, ...(this.device.primary === 'Touch' && { holdMs: 700 }) }); }

  /** Escape for the grid. Where an on-screen keyboard shows, the first Escape hides that. */
  escape() { return this.device.escape?.() ?? this.device.key('Escape'); }

  /** Opens a cell's editor with a double press, as the grid's defaults have it. */
  async edit(row, column) {
    await this.doublePress(await this.cell(row, column));
    await this.wait(`an editor opens in ${column} of row ${row}`, s => s.editing && s.editColumn === column && s.editRow === row, ['editing', 'editColumn', 'editRow', 'current']);
    return this.typingReady();
  }

  /** Waits until the platform's hidden text box holds what the editor holds: it follows a few milliseconds behind. */
  async typingReady() {
    return this.wait('the platform text box follows the editor', s => s.text == null || (s.inputBox[0] === s.text && s.inputBox[2] === s.selection[1] - s.selection[0]), ['text', 'selection', 'inputBox']);
  }

  /** Replaces the text of the open editor. */
  async retype(text) {
    await this.device.selectAll();
    await this.wait('the text is selected', s => s.selection && s.selection[1] - s.selection[0] === s.text.length, ['text', 'selection']);
    await this.typingReady();
    await this.device.type(text);
    await this.wait(`the editor holds ${text}`, s => s.text === text, ['text', 'caret', 'selection']);
  }

  ok(value, message) {
    if (!value) throw new Aborted(message);
  }

  equal(actual, expected, what) {
    if (!isDeepStrictEqual(actual, expected)) throw new Aborted(`${what}: expected ${JSON.stringify(expected)}, got ${JSON.stringify(actual)}`);
  }

  near(actual, expected, tolerance, what) {
    if (!(Math.abs(actual - expected) <= tolerance)) throw new Aborted(`${what}: expected ${expected} ± ${tolerance}, got ${actual}`);
  }
}

const strings = options => Object.fromEntries(Object.entries(options).map(([k, v]) => [k, String(v)]));
