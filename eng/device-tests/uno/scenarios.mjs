// The checks, the same for every Uno head. A check drives the app with the device's own input and asserts on the grid's state, its
// events and the platform's accessibility tree. `needs` names what a head must have; a head without it reports the check as unavailable.
import { Aborted, Skipped, Unavailable, sleep, until } from './harness.mjs';

export const checks = [];
const check = (scenario, name, needs, run, options = {}) => checks.push({ scenario, name, needs, run, ...options });

/** Content coordinates (grid units) of the point at (x, y) of the window. */
const contentAt = (s, x, y) => [(x - s.x) / s.zoom + s.offsetX, (y - s.y) / s.zoom - s.headerHeight + s.offsetY];
const center = s => ({ cx: s.x + s.width / 2, cy: s.y + s.height / 2 });
const names = (from, to) => Array.from({ length: to - from + 1 }, (_, i) => personName(from + i));
const personName = i => `${['Ada', 'Grace', 'Linus', 'Margaret', 'Alan', 'Barbara', 'Edsger', 'Donald'][i % 8]} ${String(i + 1).padStart(3, '0')}`;
const hasText = (drawn, text) => drawn.texts.some(t => typeof text === 'string' ? t.text === text : text.test(t.text));

/** The menu button of a header shows while the mouse is over it. */
const hoverHeader = async (t, name) => {
  if (!t.device.can.has('mouse')) return;
  const header = await t.header(name);
  await until('the pointer is over the header', async () => {
    await t.device.move(header.x + 20, header.cy);
    await t.device.move(header.x + 22, header.cy); // the first one only enters on Android
    return /^Header/.test((await t.state()).hover);
  });
};

// ── What docs/uno/verification.md checked by hand ──

check('base.render', 'the grid draws its headers and first rows', [], async t => {
  await t.scene();
  const drawn = await t.drawn();
  for (const text of ['Name', 'Department', 'Salary', personName(0), personName(3), 'Engineering', ...(t.device.narrow ? [] : ['2020-01-01'])])
    t.ok(hasText(drawn, text), `'${text}' is not drawn; drawn: ${drawn.texts.slice(0, 30).map(x => x.text).join(', ')}`);
  const s = await t.state();
  t.equal([s.rows, s.columns.length], [100, 7], 'rows and columns');
});

check('base.render', 'the sample shows its first page with summaries and a frozen column', [], async t => {
  await until('the sample page shows its grid', () => t.app('page', { tag: 'BasicGrid' }), 30_000);
  const s = await t.wait('the rows are there', s => s.rendered && s.rows > 100 && !s.busy, ['rows', 'rendered'], 30_000);
  t.ok(s.columns.some(c => c.freeze === 'Left'), 'no column is frozen');
  const drawn = await t.drawn();
  t.ok(drawn.texts.length > 30, `only ${drawn.texts.length} texts are drawn`);
});

check('base.touch-scroll', 'a finger drags the rows, and a fling goes on after it lifts', ['touch'], async t => {
  await t.scene({ rows: 1000 });
  const c = center(await t.state());
  await t.device.touchDrag([[c.cx, c.cy + 100], [c.cx, c.cy - 100]], { steps: 20, before: () => sleep(200) }); // held: no fling
  const dragged = await t.still();
  t.near(dragged.offsetY, 200, 25, 'the rows follow the finger');
  t.equal(dragged.selectedRows, [], 'a scroll selects nothing');
  await t.device.touchDrag([[c.cx, c.cy + 100], [c.cx, c.cy - 100]], { steps: 6, stepMs: 8 });
  const flung = await t.still();
  t.ok(flung.offsetY > dragged.offsetY + 260, `the fling moved ${flung.offsetY - dragged.offsetY}, hardly more than the finger`);
});

check('base.wheel', 'the wheel scrolls down and up, and sideways', ['wheel'], async t => {
  await t.scene({ rows: 1000, columns: wide, MaxZoom: 3, Zoom: 2 });
  const c = center(await t.state());
  await t.device.wheel(c.cx, c.cy, 0, 300);
  const down = await t.wait('the rows scroll down', s => s.offsetY > 50, ['offsetY']);
  await t.still();
  await t.device.wheel(c.cx, c.cy, 0, -150);
  await t.wait('the rows scroll back', s => s.offsetY < down.offsetY, ['offsetY']);
  await t.still();
  await t.device.wheel(c.cx, c.cy, 60, 0);
  await t.wait('the columns scroll', s => s.offsetX > 10, ['offsetX', 'maxOffsetX']);
});

check('base.selection', 'a press selects a row and makes its cell the current one', [], async t => {
  await t.scene();
  await t.press(await t.cell(3, 'Department'));
  const s = await t.wait('row 3 is selected', s => s.selectedRows.length === 1 && s.selectedRows[0] === 3, ['selectedRows', 'current']);
  t.equal(s.current, [3, 2], 'current cell');
  await t.press(await t.cell(5, 'Name'));
  await t.wait('row 5 is selected instead', s => s.selectedRows.length === 1 && s.selectedRows[0] === 5 && s.current[1] === 1, ['selectedRows', 'current']);
});

check('base.edit-text', 'a double press opens the editor, typing replaces the text, Enter commits', ['keyboard'], async t => {
  await t.scene();
  await t.edit(2, 'Name');
  await t.retype('Kim Lee');
  await t.device.key('Enter');
  const e = await t.event('CellValueChanged');
  t.equal([e.row, e.column, e.old, e.new], [2, 'Name', personName(2), 'Kim Lee'], 'the change');
  await t.wait('the editor closes', s => !s.editing, ['editing']);
  t.equal((await t.values('Name', 2, 1))[0], 'Kim Lee', 'the cell');
});

check('base.edit-text', 'Escape gives the edit up', ['keyboard'], async t => {
  await t.scene();
  await t.edit(1, 'Name');
  await t.retype('Nobody');
  await t.escape();
  await t.wait('the editor closes', s => !s.editing, ['editing']);
  t.equal((await t.values('Name', 1, 1))[0], personName(1), 'the cell');
});

check('base.edit-text', 'F2 edits with the caret at the end, and typing starts an edit', ['hardwareKeys'], async t => {
  await t.scene();
  await t.press(await t.cell(1, 'Name'));
  await t.wait('the cell is current', s => s.current?.[0] === 1, ['current']);
  await t.device.key('F2');
  await t.wait('the editor opens', s => s.editing, ['editing']);
  await t.device.key('End');
  await t.device.type('x');
  await t.wait('the letter is appended', s => s.text === `${personName(1)}x`, ['text', 'caret']);
  await t.device.key('Enter');
  await t.event('CellValueChanged', e => e.new === `${personName(1)}x`);
  await t.press(await t.cell(4, 'Name'));
  await t.wait('the cell is current', s => s.current?.[0] === 4 && !s.editing, ['current', 'editing']);
  await t.device.type('Zed');
  await t.wait('typing opened the editor on the new text', s => s.editing && s.text === 'Zed', ['editing', 'text']);
  await t.device.key('Enter');
  await t.event('CellValueChanged', e => e.row === 4 && e.new === 'Zed');
});

check('base.edit-combo', 'a pick from the list of a combo box is committed', [], async t => {
  await t.scene();
  await t.edit(1, 'Department');
  const item = await t.node('ListItem', 'Marketing').catch(async () => { // the list opens on the second press on some heads
    await t.press(await t.cell(1, 'Department'));
    return t.node('ListItem', 'Marketing');
  });
  await t.press(item);
  await t.event('CellValueChanged', e => e.column === 'Department' && e.new === 'Marketing').catch(async () => {
    await t.device.key('Enter');
    await t.event('CellValueChanged', e => e.column === 'Department' && e.new === 'Marketing');
  });
});

check('base.edit-date', 'a day picked in the calendar is committed', [], async t => {
  await t.scene({ columns: 'id,name,hired' });
  await t.edit(4, 'Hired'); // 2020-01-05
  const s0 = await t.cell(4, 'Hired');
  // The days have no accessibility elements: they are found by what is drawn below the cell.
  const below = (await t.cell(4, 'Hired')).y + 30;
  const day = await until('the calendar shows the 17th', async () => {
    const found = (await t.app('drawn')).texts.findLast(x => x.text === '17' && /* the calendar is drawn over the rows */ x.y > below && x.x >= s0.x - 250 && x.x < s0.x + 260);
    return found && { ...found, cx: found.x + found.width / 2, cy: found.y + found.height / 2 };
  });
  await t.press(day);
  await t.wait('the calendar closes or the value is committed', async s => !s.popup, ['popup', 'editing']);
  if ((await t.state()).editing) await t.device.key('Enter');
  const e = await t.event('CellValueChanged', e => e.column === 'Hired');
  t.ok(/17/.test(e.new), `the new date is ${e.new}`);
  t.equal((await t.values('Hired', 4, 1))[0], '2020-01-17', 'the cell');
});

check('base.keyboard', 'arrows, Tab, Home, End and Page Down move the current cell', ['hardwareKeys'], async t => {
  await t.scene({ EditTriggers: 'None' });
  await t.press(await t.cell(0, 'Id'));
  await t.wait('the first cell is current', s => s.current?.[0] === 0 && s.current[1] === 0, ['current']);
  const go = async (key, modifiers, expected) => {
    await t.device.key(key, modifiers);
    await t.wait(`${[...modifiers, key].join('+')} moves to ${expected}`, s => s.current[0] === expected[0] && s.current[1] === expected[1], ['current', 'gridHasFocus']);
  };
  await go('ArrowDown', [], [1, 0]);
  await go('ArrowRight', [], [1, 1]);
  await go('Tab', [], [1, 2]);
  await go('Tab', ['Shift'], [1, 1]);
  await go('End', [], [1, 6]);
  await go('Home', [], [1, 0]);
  await t.device.key('PageDown');
  await t.wait('Page Down moves by a page', s => s.current[0] > 8, ['current']);
});

check('base.tab-out', 'Tab leaves the grid at its last cell and Shift+Tab at its first', ['hardwareKeys'], async t => {
  await t.scene({ rows: 3, columns: 'id,name,quantity', EditTriggers: 'None' });
  await t.press(await t.cell(2, 'Quantity'));
  await t.wait('the last cell is current', s => s.current?.[0] === 2 && s.current[1] === 2 && s.gridHasFocus, ['current', 'focused']);
  await t.device.key('Tab');
  await t.wait('the focus is on the button after the grid', s => s.focused === 'After', ['focused', 'current']);
  await t.press(await t.cell(0, 'Id'));
  await t.wait('the first cell is current', s => s.current?.[0] === 0 && s.current[1] === 0 && s.gridHasFocus, ['current', 'focused']);
  await t.device.key('Tab', ['Shift']);
  await t.wait('the focus is on the button before the grid', s => s.focused === 'Before', ['focused', 'current']);
});

check('base.filter-popup', 'the search narrows the list of values and OK filters the rows', ['keyboard'], async t => {
  await t.scene();
  await t.press(await t.region('HeaderFilterIcon', { column: 'Department' }));
  await t.wait('the popup is open', s => s.popup === 'DrawnFilterPopup', ['popup']);
  const items = async () => (await t.nodes()).filter(n => ['CheckBox', 'ListItem', 'Text'].includes(n.role) && /Design|Engineering|Marketing|Sales|Support/.test(n.name)).map(n => n.name);
  await until('the popup lists five departments', async () => new Set(await items()).size === 5);
  const box = (await t.nodes()).find(n => n.role === 'TextBox' && n.depth > 0);
  if (box) await t.press(box);
  await t.device.type('eng');
  await until('the search leaves Engineering only', async () => { const i = await items(); return i.length === 1 && i[0].includes('Engineering'); });
  await t.press(await t.node('Button', /^OK$/));
  const s = await t.wait('only the matching rows are left', s => s.rows === 20 && s.filters.length === 1, ['rows', 'filters']);
  t.equal(s.popup, null, 'the popup');
  t.equal(new Set(await t.values('Department', 0, 20)).size, 1, 'departments shown');
});

check('base.column-resize', 'dragging the border of a header widens its column', [], async t => {
  await t.scene();
  const grip = await t.region('HeaderResizeGrip', { column: 'Name' });
  await t.drag(grip, { cx: grip.cx + 45, cy: grip.cy });
  const s = await t.wait('the column is wider', s => s.columns[1].width > 150, []);
  t.near(s.columns[1].width, 185, 12, 'the width');
  t.equal((await t.event('ColumnResized')).column, 'Name', 'the event');
});

check('base.column-reorder', 'dragging a header drops the column elsewhere', [], async t => {
  await t.scene();
  const from = await t.header('Name'), to = await t.header('Salary');
  await t.drag(from, { cx: Math.min(to.cx + 30, to.x + to.width - 5), cy: to.cy }, { steps: 20 });
  const e = await t.event('ColumnReordered');
  t.equal(e.column, 'Name', 'the column moved');
  const order = (await t.state()).columns.map(c => c.header);
  t.ok(order.indexOf('Name') > order.indexOf('Department'), `the order is ${order}`);
});

check('base.row-drag', 'a row dragged by its handle moves', [], async t => {
  await t.scene({ rows: 20, AllowRowDragDrop: true, ShowRowDragHandle: true });
  const from = await t.region('RowDragHandle', { row: 1 }), to = await t.region('RowDragHandle', { row: 5 });
  await t.drag(from, { cx: to.cx, cy: to.cy + 4 }, { steps: 20 });
  const e = await t.event('RowReordered');
  t.equal(e.from, 1, 'the row taken');
  const shown = await t.values('Name', 0, 7);
  t.ok(shown.indexOf(personName(1)) >= 4, `the rows are ${shown}`);
});

check('base.grouping', 'a group collapses and opens, and its chip ungroups', [], async t => {
  await t.scene({ GroupBy: 'Department' });
  const open = await t.wait('the rows are grouped', s => s.rows === 105, ['rows']);
  await t.press(await t.region('GroupChevron', { row: 0 }));
  await t.wait('the first group is collapsed', s => s.rows === 85, ['rows']);
  await t.still();
  await t.press(await t.region('GroupChevron', { row: 0 }));
  await t.wait('and open again', s => s.rows === open.rows, ['rows']);
  await t.still();
  await t.press(await t.region('GroupPanelChipRemove'));
  await t.wait('the rows are not grouped any more', s => s.rows === 100 && s.groups.length === 0, ['rows', 'groups']);
});

check('base.theme-button', 'the theme button of the sample goes through its themes', [], async t => {
  await until('the sample page shows its grid', () => t.app('page', { tag: 'BasicGrid' }), 30_000);
  const first = await t.wait('the grid is drawn', s => s.rendered, [], 30_000);
  const place = async () => {
    for (const name of ['Theme: Light', 'Theme: Dark', 'Theme: High Contrast', 'ThemeButton']) {
      const found = await t.app('element', { name });
      if (found?.width > 0) return found;
    }
  };
  let last; // the page slides in
  const button = await until('the theme button is at rest', async () => {
    const at = await place(), same = at && last && at.x === last.x && at.y === last.y;
    last = at;
    if (!same || !t.device.narrow || (at.x >= first.x && at.x + at.width < first.x + first.width)) return same && at;
    // The bar of buttons scrolls: bring the button to the middle, at rest before the finger lifts, or it flies on
    const middle = first.x + first.width / 2, by = Math.max(-150, Math.min(150, middle - at.cx));
    await t.device.touchDrag([[middle - by, at.cy], [middle + by, at.cy]], { steps: 30, before: () => sleep(200) });
  });
  const seen = new Set([first.background + first.foreground]);
  for (let i = 0; i < 2; i++) {
    const before = await t.state();
    await t.press(await place() ?? button); // its text changes with the theme
    const s = await t.wait('the colors change', s => s.background + s.foreground !== before.background + before.foreground, ['background', 'foreground']);
    seen.add(s.background + s.foreground);
  }
  t.equal(seen.size, 3, 'different themes seen');
});

check('base.scale', 'a change of the display scale while the app runs keeps the layout and the touch points', ['windowSize'], async t => {
  await t.scene();
  t.undo.push(() => t.device.resetWindowSize());
  const before = await t.state();
  await t.device.setWindowSize(1280, 900, 2);
  const s = await t.wait('the new scale is used', s => s.scale === 2 && !s.busy, ['scale']);
  t.equal([s.width, s.height], [before.width, before.height], 'the size in DIPs');
  await t.press(await t.cell(4, 'Salary'));
  await t.wait('a press hits the cell under it', s => s.current?.[0] === 4 && s.current[1] === 3, ['current']);
});

check('base.keyboard-avoidance', 'the edited bottom row stays above the soft keyboard', ['softKeyboard'], async t => {
  await t.scene({ rows: 200 });
  const s = await t.state();
  const row = Math.floor((s.height - s.headerHeight) / s.rowHeight) - 2;
  await t.edit(row, 'Name');
  const keyboard = await t.device.softKeyboard();
  await t.wait(`the editor is above the keyboard (${Math.round(keyboard)})`, s => s.editing && s.editorBounds && s.editorBounds.y + s.editorBounds.height <= keyboard + 1, ['editorBounds', 'offsetY']);
});

check('base.hover', 'a header lights up under the pointer', ['mouse'], async t => {
  await t.scene();
  const header = await t.header('Department');
  const fills = async () => JSON.stringify((await t.drawn()).fills);
  const before = await fills();
  await t.device.move(header.x + 20, header.cy);
  await t.wait('the pointer is over the header', s => s.hover === 'HeaderCell', ['hover']);
  await until('the header is drawn differently', async () => await fills() !== before);
  await t.device.reset();
  await until('and as before when the pointer leaves', async () => await fills() === before);
});

check('base.large-data', '100,000 rows load and the last one is a key or a scroll bar away', [], async t => {
  const started = Date.now();
  await t.scene({ rows: 100_000, EditTriggers: 'F2Key' });
  t.ok(Date.now() - started < 20_000, 'loading took 20 s');
  if (t.device.can.has('hardwareKeys')) {
    await t.pressForKeys(await t.cell(0, 'Name'));
    await t.wait('the first row is current', s => s.current?.[0] === 0, ['current']);
    await t.device.key('End', ['Control']);
    await t.wait('Ctrl+End goes to the last cell', s => s.current[0] === 99_999 && s.current[1] === 6, ['current']);
  } else await t.app('scroll', { row: 99_999 });
  const s = await t.still();
  t.near(s.offsetY, s.maxOffsetY, 1, 'the offset');
  t.ok(await t.app('cell', { row: 99_999, column: t.device.can.has('hardwareKeys') ? 'Quantity' : 'Name' }), 'the last row is not on screen');
  t.equal((await t.values('Name', 99_999, 1))[0], `${personName(7).split(' ')[0]} 100000`, 'the last name');
});

check('base.fonts', 'the Custom Fonts page draws its Japanese text and icons with the registered fonts', [], async t => {
  await until('the page shows its grid', () => t.app('page', { tag: 'CustomFonts' }), 30_000);
  await t.wait('the rows are there', s => s.rendered && s.rows > 0, ['rows'], 30_000);
  const fonts = await until('both fonts are registered', async () => {
    const f = await t.app('fonts');
    return f.japanese && f.icon && f;
  }, 20_000);
  t.ok(fonts.japanese && fonts.icon, 'a glyph is missing');
  const drawn = await t.drawn();
  t.ok(hasText(drawn, /[぀-ヿ一-鿿]/), 'no Japanese text is drawn');
});

// ── Zoom ──

const wide = 'id,name,dept,salary,hired,active,quantity,notes,site,trend,wrapped'; // wider than any screen here at zoom 2

check('zoom.pinch', 'two fingers zoom in and out about the point between them', ['pinch'], async t => {
  await t.scene({ rows: 500, AllowZoomGestures: true, columns: wide });
  await t.app('scroll', { row: 100 });
  const s = await t.still();
  const { cy } = center(s), x = s.x + s.width / 3;
  const before = contentAt(s, x, cy);
  await t.device.pinch(x, cy, 80, 160);
  const bigger = await t.still();
  t.near(bigger.zoom, 2, 0.25, 'the zoom after spreading the fingers to twice the distance');
  const after = contentAt(bigger, x, cy);
  t.near(after[1], before[1], 12, 'the row between the fingers');
  t.near(after[0], before[0], 12, 'the column between the fingers');
  await t.device.pinch(x, cy, 200, 100);
  const smaller = await t.still();
  t.near(smaller.zoom, bigger.zoom / 2, 0.15, 'the zoom after pinching to half the distance');
  t.near(contentAt(smaller, x, cy)[1], before[1], 24, 'the row between the fingers');
  t.equal(smaller.selectedRows, [], 'a pinch selects nothing');
  t.ok((await t.events('ZoomChanged')).length > 0, 'no ZoomChanged event');
});

check('zoom.pinch', 'a pinch does nothing while zooming is off', ['pinch'], async t => {
  await t.scene({ rows: 500 });
  const { cx, cy } = center(await t.state());
  await t.device.pinch(cx, cy, 80, 200);
  t.equal((await t.still()).zoom, 1, 'the zoom');
});

check('zoom.pan', 'two fingers pan the zoomed grid', ['pinch'], async t => {
  await t.scene({ rows: 500, AllowZoomGestures: true, Zoom: 2, columns: wide });
  await t.app('scroll', { row: 100 });
  const { cx, cy } = center(await t.still());
  await t.device.pinch(cx, cy, 120, 120, { dx: -80 }); // away from the left edge, where the columns cannot follow every step
  const s = await t.still();
  let moved; // read while the fingers rest: after they lift, the grid may go on by itself
  await t.device.pinch(cx, cy, 120, 120, { dx: -80, dy: -120, before: async () => { moved = await t.still(); } });
  t.near(moved.zoom, 2, 0.1, 'the zoom stays');
  t.near((moved.offsetY - s.offsetY) * 2, 120, 25, 'the rows follow the fingers');
  t.near((moved.offsetX - s.offsetX) * 2, 80, 25, 'the columns follow the fingers');
});

check('zoom.wheel', 'Ctrl and the wheel zoom about the pointer', ['wheel'], async t => {
  await t.scene({ rows: 500, AllowZoomGestures: true });
  await t.app('scroll', { row: 100 });
  const s = await t.still();
  const x = s.x + 300, { cy } = center(s);
  const before = contentAt(s, x, cy);
  for (let i = 0; i < 4; i++) await t.device.wheel(x, cy, 0, -t.device.wheelPixelsPerNotch, { modifiers: ['Control'] });
  await t.wait('the grid zooms in', s => s.zoom > 1.2, ['zoom']);
  const bigger = await t.still();
  t.near(contentAt(bigger, x, cy)[1], before[1], 12, 'the row under the pointer');
  for (let i = 0; i < 8; i++) await t.device.wheel(x, cy, 0, t.device.wheelPixelsPerNotch, { modifiers: ['Control'] });
  await t.wait('and out', s => s.zoom < 1, ['zoom']);
});

check('zoom.edit', 'at zoom 2 the editor opens on the pressed cell and a press in its text sets the caret there', ['keyboard'], async t => {
  await t.scene({ rows: 100, AllowZoomGestures: true, Zoom: 2 });
  const opened = await t.edit(2, 'Name');
  const cell = await t.cell(2, 'Name');
  t.near(opened.editorBounds.x, cell.x, 6, 'the left of the editor');
  t.near(opened.editorBounds.y, cell.y, 6, 'the top of the editor');
  t.near(opened.editorBounds.height, cell.height, 12, 'the height of the editor');
  // The texts' widths are the font's, so the place after the first letter is asked for
  const { texts } = await t.drawn();
  const text = texts.find(x => x.text === personName(2) && Math.abs(x.y - cell.y) < cell.height);
  t.ok(text, 'the text of the editor is not drawn');
  await sleep(500); // past the double press, so that this one is single
  await t.press({ cx: cell.x + 12, cy: cell.cy });
  await t.wait('the caret is at the start of the text', s => s.caret <= 1 && s.selection[0] === s.selection[1], ['caret', 'selection', 'text']);
  await t.device.type('X');
  const s = await t.wait('the letter goes in there', s => s.text.length === personName(2).length + 1, ['text', 'caret']);
  t.ok(s.text.indexOf('X') <= 1, `the text is ${s.text}`);
  await t.device.key('Enter');
  await t.event('CellValueChanged', e => e.row === 2 && e.new === s.text);
});

check('zoom.browser', 'the browser leaves Ctrl+wheel and pinches on the grid alone', ['browserZoom'], async t => {
  await t.scene({ rows: 500, AllowZoomGestures: true });
  const { cx, cy } = center(await t.state());
  const before = await t.device.browserZoom();
  await t.device.watchWheel();
  for (let i = 0; i < 4; i++) await t.device.wheel(cx, cy, 0, -100, { modifiers: ['Control'] });
  await t.wait('the grid zooms', s => s.zoom > 1.2, ['zoom']);
  const wheels = await t.device.wheels();
  t.ok(wheels.length > 0 && wheels.every(w => w.ctrl && w.prevented), `the browser was left a wheel event: ${JSON.stringify(wheels)}`);
  await t.device.pinch(cx, cy, 80, 200);
  await t.still();
  t.equal(await t.device.browserZoom(), before, 'the zoom of the page');
});

check('zoom.browser', 'with zooming off the browser keeps its Ctrl+wheel, as before the grid could zoom', ['browserZoom'], async t => {
  await t.scene({ rows: 500 });
  const { cx, cy } = center(await t.state());
  await t.device.watchWheel();
  await t.device.wheel(cx, cy, 0, -100, { modifiers: ['Control'] });
  const wheels = await until('the page has seen the wheel', async () => { const w = await t.device.wheels(); return w.length > 0 && w; });
  t.ok(wheels.every(w => w.ctrl && !w.prevented), `the grid took the wheel from the browser: ${JSON.stringify(wheels)}`);
  t.equal((await t.state()).zoom, 1, 'the zoom of the grid');
});

// ── Selection and clipboard ──

check('select.touch', 'a long press and a drag select a range of cells', ['touch'], async t => {
  await t.scene({ GridSelectionUnit: 'Cell', GridSelectionMode: 'Extended', IsRowMenuEnabled: false });
  const from = await t.cell(2, 'Name'), to = await t.cell(5, t.device.narrow ? 'Department' : 'Salary');
  await t.device.touchDrag([[from.cx, from.cy], [to.cx, to.cy]], { holdMs: 700, before: () => sleep(150) });
  const s = await t.wait('the range is selected', s => s.ranges.length === 1 && s.ranges[0][1] > s.ranges[0][0], ['ranges', 'cells', 'offsetY']);
  t.equal(s.ranges, [[2, 5, 1, t.device.narrow ? 2 : 3]], 'the range');
  t.equal(s.offsetY, 0, 'the rows do not scroll');
});

check('select.autoscroll', 'a selection dragged to the bottom edge scrolls the rows on', [], async t => {
  await t.scene({ rows: 1000, GridSelectionUnit: 'Cell', GridSelectionMode: 'Extended', IsRowMenuEnabled: false });
  const s = await t.state(), from = await t.cell(3, 'Name');
  const bottom = [from.cx + 20, s.y + s.height - 8];
  const before = () => t.wait('the rows scroll while the pointer rests at the edge', s => s.offsetY > 200, ['offsetY', 'ranges']);
  if (t.device.primary === 'Touch') await t.device.touchDrag([[from.cx, from.cy], bottom], { holdMs: 700, before });
  else await t.device.drag(from.cx, from.cy, ...bottom, { before });
  const end = await t.still();
  t.ok(end.ranges.length === 1 && end.ranges[0][0] === 3 && end.ranges[0][1] > 20, `the range is ${JSON.stringify(end.ranges)}`);
});

const selectBlock = async t => { // rows 1 and 2 of Name and Department
  await t.press(await t.cell(1, 'Name'));
  await t.wait('the cell is selected', s => s.cells === 1 && s.current[0] === 1, ['cells', 'current']);
  if (t.device.can.has('mouse')) {
    const to = await t.cell(2, 'Department');
    await t.device.click(to.cx, to.cy, { modifiers: ['Shift'] });
  } else {
    await t.device.key('ArrowDown', ['Shift']);
    await t.device.key('ArrowRight', ['Shift']);
  }
  await t.wait('the block is selected', s => s.cells === 4, ['cells', 'ranges']);
};
const block = `${personName(1)}\tEngineering\n${personName(2)}\tMarketing`;
const cells = { GridSelectionUnit: 'Cell', GridSelectionMode: 'Extended', AllowPasting: true };
const lines = text => text.replace(/\r\n?/g, '\n').replace(/\n$/, '');

check('clipboard.copy', 'the selected cells reach the system clipboard as tab-separated text', ['clipboard', 'hardwareKeys'], async t => {
  await t.scene(cells);
  await t.device.writeClipboard('before');
  await selectBlock(t);
  await t.device.key('c', [t.device.command]);
  await until('the clipboard holds the block', async () => lines(await t.device.readClipboard()) === block).catch(async e => {
    throw new Aborted(`${e.message}; it holds ${JSON.stringify(await t.device.readClipboard())}`);
  });
});

check('clipboard.paste', 'text of the system clipboard is pasted into the cells from the current one on', ['clipboard', 'hardwareKeys'], async t => {
  await t.scene(cells);
  await t.device.writeClipboard('Kim Lee\tSales\nPat Roe\tMarketing');
  await t.press(await t.cell(4, 'Name'));
  await t.wait('the cell is current', s => s.current?.[0] === 4, ['current']);
  await t.device.key('v', [t.device.command]);
  t.equal((await t.event('CellsPasted')).changes, 4, 'cells pasted');
  t.equal([await t.values('Name', 4, 2), await t.values('Department', 4, 2)], [['Kim Lee', 'Pat Roe'], ['Sales', 'Marketing']], 'the cells');
  await t.still();
  const s = await t.state();
  t.equal([s.editing, s.text], [false, null], 'the paste opened an editor and typed the text into it');
});

check('clipboard.paste', 'a paste into an open editor goes into its text', ['clipboard', 'hardwareKeys'], async t => {
  await t.scene();
  await t.device.writeClipboard('pasted text');
  await t.edit(1, 'Name');
  await t.device.selectAll();
  await t.wait('the text is selected', s => s.selection[1] - s.selection[0] === s.text.length, ['selection']);
  await t.device.key('v', [t.device.command]);
  await t.wait('the editor holds the pasted text', s => s.text === 'pasted text', ['text']);
  await t.device.key('Escape');
});

check('clipboard.cut', 'a cut empties the cells and puts them on the system clipboard', ['clipboard', 'hardwareKeys'], async t => {
  await t.scene(cells);
  await t.device.writeClipboard('before');
  await selectBlock(t);
  await t.device.key('x', [t.device.command]);
  t.equal((await t.event('CellsCleared')).cut, true, 'a cut');
  await until('the clipboard holds the block', async () => lines(await t.device.readClipboard()) === block);
  t.equal(await t.values('Name', 1, 2), ['', ''], 'the cells');
});

check('clipboard.cut', 'a paste brings back what was cut', ['clipboard', 'hardwareKeys'], async t => {
  await t.scene(cells);
  const before = [await t.values('Name', 1, 2), await t.values('Department', 1, 2)];
  await selectBlock(t);
  await t.device.key('x', [t.device.command]);
  await t.event('CellsCleared');
  t.equal(await t.values('Name', 1, 2), ['', ''], 'the cells after the cut');
  await t.press(await t.cell(1, 'Name'));
  await t.wait('the first cell is current', s => s.cells === 1 && s.current?.[0] === 1, ['cells', 'current']);
  await t.device.key('v', [t.device.command]);
  await t.event('CellsPasted');
  t.equal([await t.values('Name', 1, 2), await t.values('Department', 1, 2)], before, 'the cells after the paste');
});

check('clipboard.cut', 'the cells keep their values when the clipboard refuses the text', ['clipboard', 'hardwareKeys', 'clipboardRefusal'], async t => {
  await t.scene(cells);
  await t.device.writeClipboard('before');
  await selectBlock(t);
  t.undo.push(() => t.device.refuseClipboard(false));
  await t.device.refuseClipboard(true);
  const before = [await t.values('Name', 1, 2), await t.values('Department', 1, 2)], refused = await t.device.refusedWrites();
  await t.device.key('x', [t.device.command]);
  await until('the clipboard has refused the text', async () => await t.device.refusedWrites() > refused);
  const end = Date.now() + 2000; // longer than the grid waits for the clipboard to confirm (1 s)
  do {
    t.equal([await t.values('Name', 1, 2), await t.values('Department', 1, 2)], before, 'the cells after the refused cut');
    await sleep(100);
  } while (Date.now() < end);
  t.ok(!(await t.app('events')).some(e => e.event === 'CellsCleared'), 'cells were cleared');

  await t.device.refuseClipboard(false);
  await t.device.key('x', [t.device.command]);
  await t.event('CellsCleared');
  t.equal(await t.values('Name', 1, 2), ['', ''], 'the cells after a cut that the clipboard took');
  await until('the clipboard holds the block', async () => lines(await t.device.readClipboard()) === block);
});

check('clipboard.paste', 'the paste key works while the browser keeps the page from reading the clipboard', ['clipboard', 'hardwareKeys', 'clipboardPermission'], async t => {
  await t.scene(cells);
  await t.device.writeClipboard('Kim Lee\tSales');
  await t.press(await t.cell(4, 'Name'));
  await t.wait('the cell is current', s => s.current?.[0] === 4, ['current']);
  t.undo.push(() => t.device.refuseClipboard(false));
  await t.device.refuseClipboard(true);
  await t.device.key('v', [t.device.command]);
  await t.event('CellsPasted');
  t.equal([await t.values('Name', 4, 1), await t.values('Department', 4, 1)], [['Kim Lee'], ['Sales']], 'the cells');
});

check('base.keys-off', 'with clearing, undo and pasting off, Delete, Ctrl+Z and Ctrl+V do what they did in 1.0.0', ['clipboard', 'hardwareKeys'], async t => {
  await t.scene({ AllowCellClearing: false, AllowPasting: false, IsUndoEnabled: false, GridSelectionUnit: 'Cell', GridSelectionMode: 'Extended' });
  await t.device.writeClipboard('typed');
  await t.press(await t.cell(1, 'Name'));
  await t.wait('the cell is current', s => s.current?.[0] === 1, ['current']);
  await t.device.key('Delete');
  await t.device.key('z', [t.device.command]);
  await t.still();
  t.equal([(await t.state()).editing, await t.values('Name', 1, 1)], [false, [personName(1)]], 'after Delete and undo');
  t.equal((await t.app('events')).filter(e => /^Cell(s|Value)/.test(e.event) && e.event !== 'CellsSelected'), [], 'events');
  // The text box pastes, which is typing to the grid: it opens an editor unless the key is still held, when it does nothing
  await t.device.key('v', [t.device.command]);
  await t.still();
  const s = await t.state();
  t.ok(!s.editing || s.text === 'typed', `the paste left '${s.text}' in the editor`);
  t.equal((await t.app('events')).filter(e => e.event === 'CellsPasted' || e.event === 'CellValueChanged'), [], 'events');
});

check('base.unused-keys', 'a function key that the grid does not use opens no editor, changes no cell and reaches the app', ['keyboard'], async t => {
  await t.scene();
  await t.pressForKeys(await t.cell(2, 'Name'));
  await t.wait('the cell is current', s => s.current?.[0] === 2, ['current']);
  const reaches = t.device.can.has('hardwareKeys');
  for (const key of t.device.unusedKeys) {
    const before = (await t.events('PageKeyDown')).length;
    await t.device.key(key);
    if (reaches) await until(`${key} reaches the page`, async () => (await t.events('PageKeyDown')).length > before);
    await t.still();
    const s = await t.state();
    t.ok(!s.editing, `${key} opened an editor with ${JSON.stringify(s.text)}`);
    t.equal(s.inputBox?.[0], '', `what ${key} left in the box the grid takes text through`);
    // What a key typed unseen would be committed by the next one
    await t.device.key('ArrowDown');
    await t.device.key('ArrowUp');
    await t.still();
    t.equal(await t.values('Name', 2, 2), [personName(2), personName(3)], `the cells after ${key}`);
    t.equal((await t.state()).current, s.current, 'the current cell');
  }
  t.equal((await t.events()).filter(e => /^Cell(BeginEdit|EndEdit|ValueChanged)/.test(e.event)), [], 'events');
});

check('base.press-once', 'one press is one press: no second one, no right press and no menu', [], async t => {
  await t.scene({ IsRowMenuEnabled: true });
  await t.press(await t.cell(2, 'Name'));
  await t.event('CellTapped');
  const end = Date.now() + 1200; // longer than a long press
  while (Date.now() < end) { await t.events(); await sleep(100); }
  const seen = (await t.events()).map(e => e.event).filter(e => /Tapped|Context/.test(e));
  t.equal(seen, ['CellTapped'], 'what the press raised');
  t.equal((await t.state()).popup, null, 'a popup');
});

check('base.header-hold', 'a finger held on a header opens the column menu, which stays', ['touch'], async t => {
  await t.scene({ IsColumnMenuEnabled: true });
  const header = await t.header('Name');
  await t.device.touchDrag([[header.cx - 20, header.cy], [header.cx - 20, header.cy]], { holdMs: 900 });
  await t.wait('the menu opens', s => s.popup, ['popup']);
  const end = Date.now() + 1000;
  while (Date.now() < end) { t.ok((await t.state()).popup, 'the menu closed by itself'); await sleep(100); }
});

check('base.select-all', 'the select-all keys select every row', ['hardwareKeys'], async t => {
  await t.scene({ GridSelectionMode: 'Extended', GridSelectionUnit: 'Cell' });
  await t.press(await t.cell(1, 'Name'));
  await t.wait('the cell is selected', s => s.cells === 1, ['cells']);
  await t.device.key('a', [t.device.command]);
  await t.wait('every cell is selected', s => s.cells === 700, ['cells']);
});

check('clipboard.clear', 'Delete empties the selected cells and leaves the clipboard alone', ['clipboard', 'hardwareKeys'], async t => {
  await t.scene(cells);
  await t.device.writeClipboard('before');
  await selectBlock(t);
  await t.device.key('Delete');
  t.equal((await t.event('CellsCleared')).changes, 4, 'cells cleared');
  t.equal(await t.values('Name', 0, 4), [personName(0), '', '', personName(3)], 'the cells');
  t.equal(await t.device.readClipboard(), 'before', 'the clipboard');
});

// ── Accessibility ──

const gridElement = async t => {
  const tree = await t.device.tree();
  const grid = tree.find(n => n.name.includes('Device test'));
  if (!grid) throw new Aborted(`the platform tree has no grid; it has ${tree.map(n => `${n.role} '${n.name}'`).slice(0, 25).join(', ')}`);
  return grid;
};

check('a11y.tree', 'the platform lists the grid by name, with its size and current cell', ['platformTree'], async t => {
  await t.scene();
  const grid = await until('the grid is in the platform tree', () => gridElement(t));
  t.ok(!t.device.gridRole || grid.role === t.device.gridRole, `the role is ${grid.role}, not ${t.device.gridRole}`);
  if (t.device.hintGap) return t.ok(grid.name.includes('Device test grid'), `the name is '${grid.name}'`);
  t.ok(/100 rows, 7 columns/.test(`${grid.description} ${grid.value ?? ''}`), `the description is '${grid.description}'`);
  await t.press(await t.cell(6, 'Name'));
  await until('the description tells the current cell', async () => /row 7 column 2/.test((await gridElement(t)).description))
    .catch(async e => { throw new Aborted(`${e.message}; it is '${(await gridElement(t)).description}'`); });
});

check('a11y.tree', 'the grid is still in the platform tree after the app went to another page', ['platformTree'], async t => {
  await t.scene({ columns: 'id,name' });
  await until('the grid is in the platform tree', () => gridElement(t));
  await t.scene({ rows: 50, columns: 'id,dept' });
  await until('the grid of the new page is there', async () => t.device.hintGap
    ? (await t.device.tree()).some(n => /^Department/.test(n.name))
    : /50 rows/.test(`${(await gridElement(t)).description}`)).catch(async e => {
    // Is it the grid, or does Uno lose any page? Two pages without a grid tell.
    await t.device.restart();
    const listed = async name => (await t.device.tree()).some(n => n.name.includes(name));
    await t.app('plain', { name: 'Plain one' });
    await until('a page without a grid is in the platform tree', () => listed('Plain one'));
    await t.app('plain', { name: 'Plain two' });
    if (await until('the second page', () => listed('Plain two'), 5000).catch(() => false)) throw e;
    throw new Unavailable('Uno loses the tree of the whole window after a page change, also from one page without a grid to another (checked in this run; docs/uno/verification.md, F4, #277)');
  });
});

const cellNode = (tree, text) => tree.find(n => n.name.includes(text) || (n.value ?? '').toString().includes(text));

check('a11y.tree', 'the platform lists headers and cells with name, role and bounds', ['cells'], async t => {
  await t.scene();
  const tree = await until('the platform lists cells', async () => {
    const tree = await t.device.tree();
    return cellNode(tree, personName(2)) && tree;
  }, 20_000);
  for (const [row, column, text] of [[2, 'Name', personName(2)], [1, 'Department', 'Engineering']]) {
    const place = await t.cell(row, column);
    const node = tree.find(n => (n.name.includes(text) || String(n.value ?? '').includes(text)) && Math.abs(n.y - place.y) < 8 && n.width < place.width + 10);
    t.ok(node, `no element for ${column} of row ${row} at its place (${JSON.stringify(place)}); candidates ${JSON.stringify(tree.filter(n => n.name.includes(text)).slice(0, 4))}`);
    t.near(node.x, place.x, 4, 'left of the element');
    t.near(node.width, place.width, 6, 'width of the element');
  }
  t.ok(tree.some(n => /^Salary/.test(n.name)), 'no element for the header Salary');
});

check('a11y.identity', 'an element stays the same through a sort, and its bounds follow', ['cells', 'identity'], async t => {
  await t.scene({ rows: 8 });
  const before = await until('the cell', async () => cellNode(await t.device.tree(), personName(1)), 20_000);
  await t.press(await t.header('Name'));
  await t.event('SortChanged');
  await t.press(await t.header('Name'));
  await t.wait('the rows are sorted down', s => /Descending/.test(s.sort[0] ?? ''), ['sort']);
  await t.still();
  const after = await until('the cell again', async () => {
    const n = cellNode(await t.device.tree(), personName(1));
    return n && n.y !== before.y && n;
  });
  t.equal(after.id, before.id, 'the id of the element');
});

check('a11y.actions', 'assistive technology sorts by a header and edits a cell', ['cells', 'platformActions'], async t => {
  await t.scene();
  await until('the header', async () => (await t.device.tree()).find(n => /^Salary/.test(n.name)), 20_000);
  await t.device.perform(n => /^Salary/.test(n.name), 'activate');
  await t.event('SortChanged', e => e.column === 'Salary');
  await t.device.perform(n => n.name.includes(personName(1)), 'activate');
  await t.wait('the activated cell is current', s => s.current !== null, ['current', 'editing']);
});

check('a11y.focus', 'the grid is the focused element while it has the keyboard', ['platformTree'], async t => {
  await t.scene();
  await t.press(await t.cell(1, 'Name'));
  await t.wait('the grid has the focus', s => s.current?.[0] === 1, ['focused']);
  await until('the platform tells the grid is focused', async () => (await t.device.tree()).some(n => n.focused && n.name.includes('Device test'))).catch(async e => {
    // Is it the grid, or does Uno tell the focus of no element? A text box on a page without a grid tells.
    await t.device.restart();
    await t.app('plain', { name: 'Plain box' });
    const box = async () => (await t.device.tree()).find(n => n.name.includes('Plain box'));
    await until('the text box is in the platform tree', box);
    t.ok(await t.app('focus', { name: 'Plain box' }), 'the text box takes no focus');
    if (await until('the focus of the text box', async () => (await box()).focused, 5000).catch(() => false)) throw e;
    throw new Unavailable('Uno does not tell the platform which element has the focus, for a plain text box on a page without a grid either (checked in this run)');
  });
});

check('a11y.focus', 'a cell is edited with the keyboard while assistive technology is on', ['platformTree', 'keyboard'], async t => {
  await t.scene();
  await until('the grid is in the platform tree', () => gridElement(t));
  await t.edit(1, 'Name');
  await t.device.selectAll();
  await t.device.type('Kim');
  await t.wait('the editor holds the typed text', s => s.text === 'Kim', ['text', 'focused', 'gridHasFocus'], 5000);
  await t.device.key('Enter');
  t.equal((await t.event('CellValueChanged')).new, 'Kim', 'the new value');
});

check('a11y.announce', 'a sort is announced once', ['announce'], async t => {
  await t.scene();
  await t.device.announcements?.(); // from here on
  const said = [];
  await t.press(await t.header('Name'));
  await t.event('SortChanged');
  const collect = async () => said.push(...await t.device.announcements());
  await until('the sort is announced', async () => { await collect(); return said.some(x => /sort/i.test(x)); });
  await t.press(await t.cell(3, 'Name')); // something later, so that a second announcement would have come
  await t.wait('a cell is current', s => s.current?.[0] === 3, ['current']);
  await sleep(1000);
  await collect();
  t.equal(said.filter(x => /sort/i.test(x)).length, 1, `sort announcements in ${JSON.stringify(said)}`);
});

check('a11y.tree-grid', 'the platform tells the level and whether a node is expanded', ['cells'], async t => {
  await t.scene({ source: 'folders' });
  throw new Unavailable(t.device.treeGridGap ?? 'the platform tree of this head carries no level');
});

check('a11y.off', 'with the tree off the platform lists one element', ['platformTree'], async t => {
  await t.scene({ AccessibilityTreeMode: 'Off' });
  await until('the grid is in the platform tree', () => gridElement(t));
  await t.press(await t.cell(1, 'Name'));
  const tree = await t.device.tree();
  t.ok(!cellNode(tree.filter(n => !n.name.includes('Device test')), personName(2)), 'a cell is still listed');
});

check('a11y.single', 'nothing in the platform tree is listed twice', ['platformTree'], async t => {
  await t.scene();
  await until('the grid is in the platform tree', () => gridElement(t));
  const tree = await t.device.tree();
  // In the browser the focused input has to be in the tree: it is a text field with the grid's name (docs/uno/README.md)
  const named = tree.filter(n => n.name.includes('Device test')).map(n => n.role);
  t.equal(named.filter(role => !(t.device.gridTextField && role === 'textbox')).length, 1, 'elements named after the grid');
  t.ok(named.length <= (t.device.gridTextField ? 2 : 1), `named after the grid: ${named}`);
  const twice = tree.filter(n => n.name.includes(personName(2))).length;
  t.ok(twice <= 1, `the cell ${personName(2)} is listed ${twice} times`);
  // The box the grid takes text through is for the keyboard only
  t.ok(!tree.some(n => /textbox|textfield|edit/i.test(n.role) && !n.name && !n.ignored), 'an unnamed text box is listed next to the grid');
});

check('a11y.speech', 'the screen reader says the text of a cell and the name of a header', ['speech'], async t => {
  await t.scene();
  await t.device.screenReader(async read => {
    await until('the platform lists cells', async () => cellNode(await t.device.tree(), personName(2)), 30_000);
    const header = await read(n => /^Salary/.test(n.name)); // first: the reader goes on from where it is
    t.ok(/Salary/.test(header), `the header was read as '${header}'`);
    const cell = await read(n => n.name.includes(personName(2)));
    t.ok(cell.includes(personName(2)), `the cell was read as '${cell}'`);
  });
}, { timeout: 240_000 });

// ── System settings ──

check('os.theme', 'the grid follows the system from light to dark and back, with an editor open', ['theme'], async t => {
  t.undo.push(() => t.device.setTheme(null));
  await t.device.setTheme('light');
  await t.scene({ FollowSystemTheme: true });
  const light = await t.wait('the light theme', s => s.theme === 'Light', ['theme', 'background']);
  await t.edit(1, 'Name');
  await t.device.setTheme('dark');
  const dark = await t.wait('the dark theme', s => s.theme === 'Dark' && s.background !== light.background, ['theme', 'background'], 20_000);
  const brightness = hex => parseInt(hex.slice(1, 3), 16) + parseInt(hex.slice(3, 5), 16) + parseInt(hex.slice(5, 7), 16);
  t.ok(brightness(dark.background) < brightness(dark.foreground), `dark theme with background ${dark.background}`);
  t.ok(dark.editing, 'the editor closed');
  const text = (await t.drawn()).texts.filter(x => x.text === personName(1)).at(-1);
  t.ok(text && brightness(`#${text.color.slice(3)}`) > 380, `the text of the open editor is drawn in ${text?.color}`);
  await t.device.setTheme('light');
  await t.wait('light again', s => s.theme === 'Light' && s.background === light.background, ['theme', 'background'], 20_000);
});

check('os.contrast', 'the grid takes its high-contrast look while the system asks for it', ['contrast'], async t => {
  t.undo.push(() => t.device.setContrast(false));
  await t.scene({ FollowSystemTheme: true });
  const before = await t.state();
  await t.device.setContrast(true);
  const s = await t.wait('the high-contrast colors', s => s.background + s.foreground !== before.background + before.foreground, ['background', 'foreground', 'highContrast', 'theme'], 15_000);
  t.equal(new Set([s.background, s.foreground]), new Set(['#000000', '#FFFFFF']), 'the colors');
  await t.device.setContrast(false);
  await t.wait('the look from before', s => s.background === before.background && s.foreground === before.foreground, ['background', 'foreground'], 15_000);
});

check('os.text-size', 'the grid grows with the system\'s text size and shrinks back', ['textSize'], async t => {
  t.undo.push(() => t.device.setTextSize(1));
  await t.device.setTextSize(1);
  await t.scene({ TextScaling: 'FollowSystem' });
  const before = await t.state();
  t.near(before.textScale, 1, 0.05, 'the text scale at the start');
  await t.device.setTextSize(1.5);
  // A browser does not tell when its font size changes: the grid reads it when it loads (README, Built-in themes)
  const load = async () => { if (t.device.textSizeOnLoad) await t.scene({ TextScaling: 'FollowSystem' }); };
  await load();
  const s = await t.wait('the text grows', s => s.textScale > 1.2, ['textScale', 'fontSize'], 15_000);
  t.ok(s.fontSize > before.fontSize * 1.15 && s.rowHeight > before.rowHeight, `font ${before.fontSize} to ${s.fontSize}, rows ${before.rowHeight} to ${s.rowHeight}`);
  await t.device.setTextSize(1);
  await load();
  await t.wait('and shrinks back', s => Math.abs(s.textScale - before.textScale) < 0.05 && s.rowHeight === before.rowHeight, ['textScale', 'rowHeight'], 15_000);
});

// ── Text ──

// Tab, Shift+Tab and Enter right after typing. On iOS a hardware keyboard's keys reach the text box only as text, and a soft
// keyboard's Return does so everywhere: the grid took the key inside the text box's change, and on iOS the app ended (#44).
const typedKeys = t => ({
  hardware: (key, modifiers = []) => (t.device.hardwareKey ?? t.device.key).call(t.device, key, modifiers),
  changes: async () => (await t.events('CellValueChanged')).map(e => `${e.column} ${e.row}: ${e.new}`),
  editing: (column, row) => t.wait(`${column} of row ${row} is edited`, s => s.editing && s.editColumn === column && s.editRow === row, ['editing', 'editColumn', 'editRow', 'text']),
});

check('text.typed-keys', 'Tab and Return after typing move and commit once, into a combo box, a longer and a shorter text', ['keyboard'], async t => {
  const { hardware, changes, editing } = typedKeys(t);
  const note = 'A note that is longer than any of the names';
  await t.scene({ columns: 'id,name,dept,notes' });
  await t.edit(1, 'Name');
  await t.retype('Kim Lee');
  await hardware('Tab'); // to a combo box, which takes no text: the soft keyboard is hidden
  await editing('Department', 1);
  await hardware('Tab'); // to a longer text
  await editing('Notes', 1);
  await t.retype(note);
  await hardware('Tab'); // past the last column, to the shorter name of the next row
  await editing('Name', 2);
  await t.retype('Zed');
  await t.device.key('Enter'); // the soft keyboard's Return where there is one
  await t.wait('Return commits', s => !s.editing, ['editing', 'text']);
  await t.still();
  t.equal(await t.values('Name', 1, 2), ['Kim Lee', 'Zed'], 'the names');
  t.equal(await t.values('Notes', 1, 1), [note], 'the note');
  t.equal(await changes(), ['Name 1: Kim Lee', `Notes 1: ${note}`, 'Name 2: Zed'], 'each value is committed once');
  t.equal((await t.state()).inputBox[0], '', 'the platform text box holds no tab or line break');
});

check('text.typed-keys', 'Shift+Tab after typing commits once and goes back to the cell before', ['keyboard'], async t => {
  const { hardware, changes, editing } = typedKeys(t);
  await t.scene({ columns: 'id,name,notes' });
  await t.edit(1, 'Notes');
  await t.retype('Short');
  await hardware('Tab', ['Shift']);
  await editing('Name', 1);
  t.equal((await t.state()).text, personName(1), 'the text of the cell before');
  await t.still();
  t.equal(await changes(), ['Notes 1: Short'], 'the value is committed once');
});

check('text.typed-keys', 'a hardware keyboard\'s Enter after typing commits once', ['keyboard'], async t => {
  const { hardware, changes } = typedKeys(t);
  await t.scene({ columns: 'id,name,notes' });
  await t.edit(1, 'Name');
  await t.retype('Zed');
  await hardware('Enter');
  await t.wait('Enter commits', s => !s.editing, ['editing', 'text']);
  await t.still();
  t.equal(await changes(), ['Name 1: Zed'], 'the value is committed once');
});

check('text.ime', 'an input method composes Japanese in the editor, and the commit replaces the composition', ['ime'], async t => {
  await t.device.prepareIme?.();
  await t.scene();
  await t.edit(1, 'Name');
  await t.device.selectAll();
  await t.device.key('Backspace');
  await t.wait('the editor is empty', s => s.text === '', ['text']);
  await t.device.compose(['に', 'にほ', 'にほん', '日本'], '日本', async text => {
    await t.wait(`the composition ${text} is shown`, s => s.text === text && s.composition, ['text', 'composition']);
  });
  await t.wait('the text is committed once', s => s.text === '日本' && !s.composition, ['text', 'composition', 'caret']);
  await t.device.compose(['ご'], '語');
  await t.wait('and a second one after it', s => s.text === '日本語' && !s.composition, ['text', 'composition', 'caret']);
  await t.device.key('Enter');
  await t.event('CellValueChanged', e => e.new === '日本語');
});

check('text.ime', 'characters outside the basic plane are typed and deleted whole', ['ime'], async t => {
  await t.scene();
  await t.edit(1, 'Name');
  await t.device.selectAll();
  await t.device.compose(['𠮷'], '𠮷野');
  await t.wait('both characters are there', s => s.text === '𠮷野' && s.caret === 3, ['text', 'caret']);
  await t.device.key('Backspace');
  await t.device.key('Backspace');
  await t.wait('two deletes empty the text', s => s.text === '', ['text', 'caret']);
  await t.device.key('Escape');
});

const languages = ['de', 'es', 'fr', 'it', 'ja', 'ko', 'pt-BR', 'zh-Hans'];
for (const language of languages)
  check('text.languages', `${language}: pager, filter panel and filter popup show no cut-off label`, [], async t => {
    await t.scene({ Culture: language, rows: 500, PageSize: 20, FilterPanelVisibility: 'Always', ShowFilterRow: true, ShowGroupPanel: true, NewRowPosition: 'Top',
      'Salary.Width': 160, columns: 'name,dept,salary' }); // wide enough for the longest placeholder of the filter row
    const own = new Set([...names(0, 60), 'Design', 'Engineering', 'Marketing', 'Sales', 'Support', 'Name', 'Department', 'Salary', 'Id', 'Person', 'Work']);
    const cut = async where => {
      await t.still();
      const { texts } = await t.drawn();
      const bad = texts.filter(x => x.cutOff && !own.has(x.text) && x.text !== '…' && x.width > 0);
      t.equal(bad.map(x => `${x.text} (${Math.round(x.textWidth)} of ${Math.round(x.width)})`), [], `labels cut off ${where}`);
      return texts.map(x => x.text);
    };
    const english = await (async () => { await t.set({ Culture: '' }); await t.still(); return (await t.drawn()).texts.map(x => x.text); })();
    await t.set({ Culture: language });
    const shown = await cut('in the grid');
    t.ok(shown.some(text => !english.includes(text)), 'the grid is still in English');
    await t.press(await t.region('HeaderFilterIcon', { column: 'Department' }));
    await t.wait('the filter popup', s => s.popup, ['popup']);
    await cut('in the filter popup');
    await t.device.key('Escape').catch(() => {});
  });

check('text.languages', 'every language: the column menu and the operator menu show no cut-off label', [], async t => {
  for (const language of languages) {
    await t.scene({ Culture: language, IsColumnMenuEnabled: true, ShowColumnMenuButton: true, ShowFilterRow: true, AllowColumnFreezing: true, 'Id.Width': 160, 'Salary.Width': 160,
      columns: 'id,name,dept,salary' });
    for (const region of ['HeaderMenuButton', 'FilterRowOperator']) {
      await hoverHeader(t, 'Name');
      await t.press(await t.region(region, { column: 'Name' }));
      await t.wait(`${language}: the menu of ${region}`, s => s.popup, ['popup']);
      await t.still();
      const bad = (await t.drawn()).texts.filter(x => x.cutOff && x.text.trim() && !['Name', 'Department', 'Salary', 'Id'].includes(x.text));
      t.equal(bad.map(x => `${x.text} (${Math.round(x.textWidth)} of ${Math.round(x.width)})`), [], `${language}: labels cut off in the menu of ${region}`);
      await t.press(await t.cell(8, 'Id')); // a press outside closes it
      await t.wait('the menu closes', s => !s.popup, ['popup']);
      await t.still();
    }
  }
}, { timeout: 180_000 });

// ── Features ──

check('feature.filter-row', 'typing in a filter cell filters, its clear button restores', ['keyboard'], async t => {
  await t.scene({ ShowFilterRow: true });
  await t.press(await t.region('FilterRowCell', { column: 'Name' }));
  await t.wait('the filter cell takes the keyboard', s => s.focusArea === 'FilterRow' || s.text !== null, ['focusArea', 'text']);
  await t.device.type('Ada');
  await t.wait('the rows are filtered', s => s.rows === 13 && s.filters[0] === 'Name', ['rows', 'filters', 'text']);
  await t.device.key('Enter'); // an open cell has no clear button
  await t.wait('the filter cell closes', s => s.text === null, ['text', 'focusArea']);
  await t.press(await t.region('FilterRowClear', { column: 'Name' }));
  await t.wait('all rows are back', s => s.rows === 100 && s.filters.length === 0, ['rows', 'filters']);
});

check('feature.header-bands', 'bands are drawn above their columns, and their edge resizes them', [], async t => {
  await t.scene({ Bands: true });
  const drawn = await t.drawn();
  t.ok(hasText(drawn, 'Person') && hasText(drawn, 'Work'), 'the bands are not drawn');
  const band = drawn.texts.find(x => x.text === 'Person'), header = drawn.texts.find(x => x.text === 'Name');
  t.ok(band.cy < header.cy, 'the band is not above its column');
  const before = await t.state();
  const width = s => s.columns.filter(c => ['Name', 'Department'].includes(c.header)).reduce((sum, c) => sum + c.width, 0);
  const grip = await t.region('BandResizeGrip', { column: 'Person' });
  await t.drag(grip, { cx: grip.cx + 60, cy: grip.cy });
  await t.wait('both columns are wider', s => width(s) > width(before) + 40 && s.columns.find(c => c.header === 'Name').width > 150, []);
});

check('feature.filter-panel', 'the panel says what is filtered and clears it', ['keyboard'], async t => {
  await t.scene({ FilterPanelVisibility: 'WhenFiltered', ShowFilterRow: true });
  t.ok(!await t.hasRegion('FilterPanel'), 'the panel shows without a filter');
  await t.press(await t.region('FilterRowCell', { column: 'Name' }));
  await t.device.type('Ada');
  await t.wait('the rows are filtered', s => s.rows === 13, ['rows']);
  const panel = await t.region('FilterPanel');
  const text = (await t.drawn()).texts.filter(x => x.cy > panel.y && x.cy < panel.y + panel.height).map(x => x.text).join(' ');
  t.ok(/Name/.test(text) && /Ada/.test(text), `the panel reads '${text}'`);
  await t.device.hideKeyboard?.(); // it covers the panel of a phone
  await t.press(await t.region('FilterPanelClearAll'));
  await t.wait('all rows are back', s => s.rows === 100, ['rows']);
  await until('the panel goes', async () => !await t.hasRegion('FilterPanel'));
});

check('feature.group-panel', 'a header dragged to the panel groups, a chip dragged out ungroups', [], async t => {
  await t.scene({ ShowGroupPanel: true, AllowGroupingByDrag: true });
  const header = await t.header('Department'), s = await t.state();
  await t.dragHeader(header, { cx: header.cx, cy: s.y + 14 });
  await t.event('GroupDropping');
  await t.wait('the rows are grouped', s => s.groups[0] === 'Department' && s.rows === 105, ['groups', 'rows']);
  await t.still();
  const chip = await t.region('GroupPanelChip');
  await t.drag({ cx: chip.x + 20, cy: chip.cy }, { cx: chip.x + 60, cy: s.y + s.height / 2 }, { steps: 20 });
  await t.wait('the rows are not grouped any more', s => s.groups.length === 0 && s.rows === 100, ['groups', 'rows']);
});

check('feature.header-keyboard', 'the keyboard reaches a header, sorts by it and opens its filter', ['hardwareKeys'], async t => {
  await t.scene({ AllowHeaderKeyboardNavigation: true, EditTriggers: 'F2Key' });
  await t.press(await t.cell(0, 'Name'));
  await t.wait('the first row is current', s => s.current?.[0] === 0, ['current']);
  await t.device.key('ArrowUp');
  await t.wait('the header has the focus', s => s.focusedHeader === 'Name', ['focusedHeader', 'focusArea']);
  await t.device.key('ArrowRight');
  await t.wait('the next header has it', s => s.focusedHeader === 'Department', ['focusedHeader']);
  await t.device.key('Enter');
  await t.wait('the rows are sorted', s => /^Department Ascending/.test(s.sort[0] ?? ''), ['sort']);
  await t.device.key('ArrowDown', ['Alt']);
  await t.wait('the filter popup opens', s => s.popup === 'DrawnFilterPopup', ['popup']);
  await t.escape();
  await t.wait('and closes', s => !s.popup, ['popup']);
});

check('feature.wrapped-headers', 'a long header wraps and the header row grows with it', [], async t => {
  await t.scene({ columns: 'id,wrapped,dept', HeaderHeight: 24 });
  const before = await t.cell(0, 'Id');
  await t.scene({ columns: 'id,wrapped,dept', HeaderHeight: 24, AutoHeaderHeight: true });
  await until('the first row starts lower', async () => (await t.cell(0, 'Id')).y > before.y + 5);
});

check('feature.column-freezing', 'the line beside the frozen columns is dragged to another column', [], async t => {
  await t.scene({ AllowColumnFreezing: true, 'Id.FreezeMode': 'Left' });
  const id = await t.header('Id'), name = await t.header('Name'), row = await t.cell(3, 'Id');
  await t.drag({ cx: id.x + id.width, cy: row.cy }, { cx: name.x + name.width, cy: row.cy }, { steps: 20 });
  const e = await t.event('ColumnFreezeChanged');
  t.equal([e.column, e.mode], ['Name', 'Left'], 'the column frozen');
});

check('feature.column-freezing', 'the column menu freezes a column', [], async t => {
  await t.scene({ AllowColumnFreezing: true, IsColumnMenuEnabled: true, ShowColumnMenuButton: true });
  await hoverHeader(t, 'Name');
  await t.press(await t.region('HeaderMenuButton', { column: 'Name' }));
  await t.press(await t.node('MenuItem', /Freeze left/i));
  await t.event('ColumnFreezeChanged', e => e.column === 'Name' && e.mode === 'Left');
});

check('feature.new-item-row', 'text typed in the new-item row adds an item', ['keyboard'], async t => {
  await t.scene({ rows: 5, NewRowPosition: 'Top' });
  const row = await t.region('NewItemRow', { column: 'Name' });
  await t.press(row);
  await t.wait('an editor opens', s => s.editing || s.text !== null, ['editing', 'focusArea', 'current']).catch(async () => {
    await t.doublePress(row);
    await t.wait('an editor opens', s => s.editing, ['editing', 'focusArea', 'current']);
  });
  await t.device.type('New Person');
  await t.wait('the text is in the editor', s => s.text === 'New Person', ['text', 'editColumn']);
  await t.device.key('Enter');
  await t.press(await t.cell(3, 'Name')); // leaving the row commits it
  const e = await t.event('NewItemCommitted');
  t.equal(e.item, 'New Person', 'the item');
  await t.wait('there is one more row', s => s.items === 6, ['items', 'rows']);
});

check('feature.row-edit', 'the cells of a row commit together, and Escape gives them all up', ['keyboard'], async t => {
  await t.scene({ EditCommitUnit: 'Row' });
  await t.edit(2, 'Name');
  await t.retype('Kim Lee');
  await t.device.key('Tab'); // Enter would leave the row
  await t.wait('the row is still being edited', s => s.rowEditing, ['rowEditing', 'editing']);
  await t.press(await t.cell(6, 'Name'));
  const e = await t.event('RowEditEnded');
  t.equal([e.committed, e.changes], [true, 1], 'the row edit');
  await t.forget();
  await t.edit(3, 'Name');
  await t.retype('Nobody');
  await t.device.key('Tab');
  await t.wait('the row is being edited', s => s.rowEditing, ['rowEditing', 'editing']);
  for (let i = 0; i < 3 && (await t.state()).editing; i++) await t.escape(); // the next cell's list, then its editor
  await t.wait('no editor is open', s => s.rowEditing && !s.editing, ['rowEditing', 'editing']);
  await t.device.key('Escape');
  t.equal((await t.event('RowEditEnded')).committed, false, 'the row edit given up');
  t.equal(await t.values('Name', 2, 2), ['Kim Lee', personName(3)], 'the cells');
});

check('feature.undo', 'the undo keys take an edit back and the redo keys do it again', ['hardwareKeys'], async t => {
  await t.scene({ IsUndoEnabled: true });
  await t.edit(1, 'Name');
  await t.retype('Kim Lee');
  await t.device.key('Enter');
  await t.wait('the edit can be undone', s => s.canUndo && !s.editing, ['canUndo', 'editing']);
  await t.device.key('z', [t.device.command]);
  await until('the old name is back', async () => (await t.values('Name', 1, 1))[0] === personName(1));
  await t.device.key('z', [t.device.command, 'Shift']);
  await until('the new name is back', async () => (await t.values('Name', 1, 1))[0] === 'Kim Lee');
});

check('feature.undo', 'in an open editor the undo keys take its typing back, not an edit', ['hardwareKeys'], async t => {
  await t.scene({ IsUndoEnabled: true });
  await t.edit(1, 'Name');
  await t.retype('Kim Lee');
  await t.device.key('z', [t.device.command]);
  const s = await t.wait('the typing is undone', s => s.editing && s.text !== 'Kim Lee', ['editing', 'text']);
  t.equal(s.canUndo, false, 'an edit to undo');
  await t.device.key('Escape');
});

check('feature.read-only', 'a locked cell opens no editor, the next row does', [], async t => {
  await t.scene({ LockedRows: '2' }); // the second row
  await t.doublePress(await t.cell(1, 'Name'));
  await t.wait('the locked cell is current', s => s.current?.[0] === 1, ['current']);
  await t.edit(2, 'Name');
  t.equal((await t.events('CellBeginEdit')).map(e => e.row), [2], 'rows whose editor opened');
});

check('feature.pinned-rows', 'a pinned row stays in view and first through a scroll and a sort', [], async t => {
  await t.scene({ PinTop: '50', rows: 500 });
  t.equal((await t.state()).pinnedTop, 1, 'pinned rows');
  t.equal((await t.values('Name', 0, 1))[0], personName(50), 'the first row');
  const place = await t.cell(0, 'Name');
  await t.app('scroll', { row: 300 });
  await t.still();
  t.equal((await t.cell(0, 'Name')).y, place.y, 'the place of the pinned row');
  await t.press(await t.header('Name'));
  await t.event('SortChanged');
  t.equal((await t.values('Name', 0, 2)), [personName(50), personName(0)], 'the first rows after the sort');
});

check('feature.row-details', 'the chevron opens the details of a row and closes them', [], async t => {
  await t.scene({ columns: 'details,id,name,hidden', rows: 50 });
  const before = await t.cell(2, 'Name');
  await t.press(await t.region('RowDetailsToggle', { row: 1 }));
  t.equal((await t.event('RowDetailsExpandedChanged')).expanded, true, 'the details');
  await t.still();
  t.ok((await t.cell(2, 'Name')).y > before.y + 15, 'the next row did not move down');
  t.ok(hasText(await t.drawn(), /Hidden notes/), 'the details do not show the hidden column');
  await t.press(await t.region('RowDetailsToggle', { row: 1 }));
  await t.event('RowDetailsExpandedChanged', e => !e.expanded);
  await t.still();
  t.near((await t.cell(2, 'Name')).y, before.y, 1, 'the next row');
});

check('feature.row-resize', 'the bottom edge of a row is dragged to make it taller', [], async t => {
  await t.scene({ AllowRowResize: true, ShowRowDragHandle: true });
  const grip = await t.region('RowResizeGrip', { row: 2 }), before = await t.cell(2, 'Name');
  await t.drag(grip, { cx: grip.cx, cy: grip.cy + 40 });
  const e = await t.event('RowResized');
  t.equal(e.row, 2, 'the row');
  t.near((await t.cell(2, 'Name')).height, before.height + 40, 6, 'the height');
});

check('feature.paging', 'the pager goes to the next, a numbered and the last page', [], async t => {
  await t.scene({ PageSize: 20 });
  await t.wait('the first of five pages', s => s.pages === 5 && s.page === 0 && s.rows === 20, ['pages', 'page', 'rows']);
  const button = async name => { await t.still(); return t.node('Button', name); }; // the buttons move with the numbers between them
  await t.press(await button(/next/i));
  await t.wait('page 2', s => s.page === 1, ['page']);
  t.equal((await t.values('Name', 0, 1))[0], personName(20), 'its first row');
  await t.press(await button(/last/i));
  await t.wait('the last page', s => s.page === 4, ['page']);
  await t.press(await button(/first/i));
  await t.wait('the first page', s => s.page === 0, ['page']);
});

check('feature.virtual-source', 'a source of a million rows loads what is on screen', [], async t => {
  await t.scene({ source: 'virtual', ShowSkeletonRows: true });
  const s = await t.wait('the rows are counted', s => s.rows > 100_000, ['rows'], 20_000);
  await until('the first rows load', async () => /\S/.test((await t.values('Customer', 0, 1))[0] ?? ''), 20_000);
  await t.app('scroll', { row: Math.floor(s.rows / 2) });
  const middle = await t.still();
  const row = Math.floor(middle.rows / 2) + 2;
  await until('the rows in the middle load', async () => /\S/.test((await t.values('Customer', row, 1))[0] ?? ''), 20_000);
  await t.press(await t.cell(row, 'Customer'));
  await t.wait('and can be selected', s => s.current?.[0] === row, ['current']);
});

check('feature.skeletons', 'rows still to come are drawn as bars, then as text', [], async t => {
  await t.scene({ source: 'virtual', ShowSkeletonRows: true });
  await until('the first rows load', async () => /\S/.test((await t.values('Customer', 0, 1))[0] ?? ''), 20_000);
  const loaded = (await t.drawn()).texts.length;
  await t.app('scroll', { row: 400_000 });
  const during = await t.drawn();
  const s = await t.state();
  t.ok(during.texts.length < loaded / 2, `${during.texts.length} texts are drawn while the rows load, ${loaded} when they are there`);
  t.ok(Object.values(during.fills).some(n => n >= 20), 'no bars are drawn');
  t.ok(s.rows > 400_000, 'the source is too short');
  await until('the rows are drawn', async () => (await t.drawn()).texts.length >= loaded * 0.8, 20_000);
});

check('feature.tooltips', 'the full text of a cut-off cell shows after the pointer rests', ['mouse'], async t => {
  await t.scene({ columns: 'id,name,notes,dept', CellTooltipMode: 'WhenTruncated', TooltipDelay: 300 });
  const name = await t.cell(2, 'Name'), notes = await t.cell(2, 'Notes');
  await t.device.move(name.cx, name.cy);
  await sleep(500); // longer than the delay: a text that fits has no tooltip
  await t.device.move(notes.cx, notes.cy);
  const e = await t.event('TooltipOpening');
  t.ok(/^Note 3:.*shown in$/.test(e.text), `the tooltip reads '${e.text}'`);
  t.equal((await t.events('TooltipOpening')).length, 1, 'tooltips');
  await until('the tooltip is drawn', async () => (await t.drawn()).texts.filter(x => /^Note 3:/.test(x.text)).length > 1);
});

check('feature.flash', 'a changed value flashes and fades', [], async t => {
  await t.scene({ 'Salary.ValueFlash': 'UpDown' });
  const before = new Set(Object.keys((await t.drawn()).fills));
  await t.app('change', { row: 2, salary: 9000 });
  await until('the cell is filled with a new color', async () => Object.keys((await t.drawn()).fills).some(c => !before.has(c)), 3000);
  await until('the color fades', async () => !Object.keys((await t.drawn()).fills).some(c => !before.has(c)), 5000);
});

check('feature.conditional-formatting', 'rules color the cells that meet them, also after an edit', ['keyboard'], async t => {
  await t.scene({ FormatRules: true, columns: 'id,salary,quantity' });
  const green = async () => (await t.drawn()).fills['#FF01C864'] ?? 0, bars = async () => (await t.drawn()).fills['#FF0264C8'] ?? 0;
  const before = await green();
  t.ok(before > 3, `${before} green cells`);
  t.ok(await bars() > 3, 'no data bars');
  await t.edit(1, 'Salary'); // 1010, below the limit of 1050
  await t.retype('5000');
  await t.device.key('Enter');
  await t.event('CellValueChanged', e => e.row === 1);
  await until('one more cell is green', async () => await green() === before + 1);
});

check('feature.hyperlink', 'a press on the link asks the system to open it', [], async t => {
  await t.scene({ columns: 'id,site,name' });
  const cell = await t.cell(3, 'Site');
  await t.press({ cx: cell.x + 30, cy: cell.cy });
  t.equal((await t.event('HyperlinkTapped')).uri, 'https://example.com/people/4', 'the link');
  t.equal((await t.event('Launch')).uri, 'https://example.com/people/4', 'what the system is asked to open');
});

check('feature.sparkline', 'a sparkline is drawn for each row, as a line and as columns', [], async t => {
  await t.scene({ columns: 'id,name,trend', rows: 10 });
  t.ok((await t.drawn()).polylines >= 10, `${(await t.drawn()).polylines} lines for 10 rows`);
  await t.scene({ columns: 'id,name,trend', rows: 10, 'Trend.SparklineKind': 'Column' });
  const drawn = await t.drawn();
  t.ok(Object.values(drawn.fills).some(n => n >= 50), `fewer than 50 columns for 10 rows of 5 values: ${JSON.stringify(drawn.fills)}`);
});

check('feature.image-export', 'the grid renders to a PNG', [], async t => {
  await t.scene({ rows: 30 });
  await t.app('export');
  const image = await until('the image', () => t.app('exported'), 20_000);
  t.ok(image.width > 500 && image.height > 30 * 20 && image.colors > 3, JSON.stringify(image));
});

check('feature.pointer-enter-exit', 'the pointer enters and leaves cells in turn', ['mouse'], async t => {
  await t.scene();
  const a = await t.cell(2, 'Name'), b = await t.cell(3, 'Department');
  await t.device.move(a.cx, a.cy);
  await t.event('CellPointerEntered', e => e.row === 2 && e.column === 'Name');
  await t.device.move(b.cx, b.cy);
  await t.event('CellPointerEntered', e => e.row === 3 && e.column === 'Department');
  await t.device.reset();
  await t.event('CellPointerExited', e => e.row === 3);
  const order = (await t.events()).filter(e => e.event.startsWith('CellPointer') && e.row >= 2).map(e => `${e.event.slice(11)} ${e.row}`);
  t.equal(order, ['Entered 2', 'Exited 2', 'Entered 3', 'Exited 3'], 'the events');
});

check('feature.cursors', 'the cursor tells a link and a column border', ['mouse', 'cursor'], async t => {
  await t.scene({ columns: 'id,site,name' });
  const cell = await t.cell(1, 'Site'), grip = await t.region('HeaderResizeGrip', { column: 'Site' });
  await t.device.move(cell.x + 30, cell.cy);
  await t.wait('the grid asks for a hand', s => s.cursor === 'Hand', ['cursor', 'hover']);
  await until('the system shows a hand', async () => /pointer|hand/i.test(await t.device.cursor())).catch(async e => { throw new Aborted(`${e.message}: ${await t.device.cursor()}`); });
  await t.device.move(grip.cx, grip.cy);
  await until('the system shows the resize cursor', async () => /ew-resize|col-resize|resize/i.test(await t.device.cursor())).catch(async e => { throw new Aborted(`${e.message}: ${await t.device.cursor()}`); });
});

check('feature.tree-grid', 'a node opens and closes by its chevron and by the arrow keys', [], async t => {
  await t.scene({ source: 'folders' });
  const closed = await t.state();
  await t.press(await t.region('TreeExpander', { row: 0 }));
  t.equal((await t.event('NodeExpanded')).level, 0, 'the level of the node');
  const open = await t.wait('its children are shown', s => s.rows > closed.rows, ['rows']);
  await t.still();
  await t.press(await t.region('TreeExpander', { row: 0 }));
  await t.event('NodeCollapsed');
  await t.wait('as many rows as before', s => s.rows === closed.rows, ['rows']);
  if (!t.device.can.has('hardwareKeys')) return;
  await t.still();
  await t.pressForKeys(await t.cell(0, 'Size'));
  await t.wait('the node is current', s => s.current?.[0] === 0 && s.gridHasFocus, ['current']);
  await t.device.key('Home');
  await t.device.key('ArrowRight');
  await t.wait('Right opens the node', s => s.rows === open.rows, ['rows', 'current']);
  await t.still();
  await t.device.key('ArrowLeft');
  await t.wait('Left closes it', s => s.rows === closed.rows, ['rows', 'current']);
});

check('feature.custom-filter-popup', 'a popup of the app\'s own filters the column', [], async t => {
  await t.scene({ 'Quantity.FilterPopup': 'range', rows: 101, columns: 'id,name,quantity' });
  await t.press(await t.region('HeaderFilterIcon', { column: 'Quantity' }));
  await t.wait('the popup of the app', s => s.popup === 'RangePopup', ['popup']);
  const range = (await t.drawn()).texts.find(x => x.text === '100 to 499');
  t.ok(range, 'the ranges are not drawn');
  await t.press(range);
  await t.wait('one row is left', s => s.rows === 1 && !s.popup, ['rows', 'popup']);
  t.equal(await t.values('Quantity', 0, 1), ['100'], 'its value');
});

void Skipped; void Unavailable;
