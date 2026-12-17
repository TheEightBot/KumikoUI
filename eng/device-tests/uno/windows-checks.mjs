// What only the Windows heads can be asked: every element through a client of UI Automation, its patterns, and the events a screen
// reader follows. Same form as scenarios.mjs, and the same scenario names.
import { Aborted, Unavailable, sleep, until } from './harness.mjs';

export const own = [];
const check = (scenario, name, needs, run, options = {}) => own.push({ scenario, name, needs, run, ...options });
/** Shared checks that these take the place of: they only report that they cannot run. */
export const replaces = [
  ['a11y.tree-grid', /level and whether a node is expanded/],
  ['a11y.speech', /./],
  ['text.ime', /outside the basic plane/],
];

const GRID = 'KumikoDataGrid'; // the class of the grid's element
const personName = i => `${['Ada', 'Grace', 'Linus', 'Margaret', 'Alan', 'Barbara', 'Edsger', 'Donald'][i % 8]} ${String(i + 1).padStart(3, '0')}`;
const brief = n => `${n.role} '${n.name}' at ${[n.x, n.y, n.width, n.height].map(Math.round)}`;

/** The elements inside the grid, once the platform lists them. */
const inside = (t, test = () => true) => until('the platform lists the elements of the grid', async () => {
  const nodes = await t.device.tree(GRID);
  return nodes.length > 0 && test(nodes) && nodes;
}, 20_000);

const gridNode = async t => (await t.device.tree()).find(n => n.class === GRID) ?? (() => { throw new Aborted('no element of the grid'); })();

const find = async (t, name, test = () => true) => until(`the element '${name}'`, async () => (await t.device.tree(GRID)).find(n => n.name === name && test(n)));

/** Compares every cell and header on the screen with what the grid itself says about it. Tolerance in DIPs. */
async function compareBounds(t, what) {
  await t.still();
  const tree = await inside(t);
  const nodes = (await t.nodes()).filter(n => ['Cell', 'ColumnHeader'].includes(n.role) && (n.name || n.value) && n.width > 2 && n.height > 2 && !/Offscreen/.test(n.states));
  t.ok(nodes.length > 30, `${what}: only ${nodes.length} cells and headers`);
  const left = [...tree], wrong = [];
  for (const node of nodes) {
    const text = node.name || node.value;
    const i = left.findIndex(e => e.name === text && Math.abs(e.x - node.x) <= 1 && Math.abs(e.y - node.y) <= 1 && Math.abs(e.width - node.width) <= 1 && Math.abs(e.height - node.height) <= 1);
    if (i < 0) wrong.push(`${text} at ${[node.x, node.y, node.width, node.height].map(Math.round)}, the platform has ${tree.filter(e => e.name === text).map(brief).slice(0, 3).join('; ') || 'none'}`);
    else left.splice(i, 1);
  }
  t.equal(wrong.slice(0, 5), [], `${what}: ${wrong.length} of ${nodes.length} elements are not in their place`);
  return nodes.length;
}

check('a11y.tree', 'the bounds of every cell and header are where it is drawn: as opened, scrolled, and at zoom 1.5', ['cells'], async t => {
  const columns = 'id,name,dept,salary,hired,active,quantity,notes,site,trend,wrapped';
  await t.scene({ rows: 500, columns, 'Id.FreezeMode': 'Left', MaxZoom: 3 });
  t.ok((await t.state()).scale > 1, 'the display scale is 100%: the pixels of UI Automation and the units of the app are the same, so this shows nothing');
  await compareBounds(t, 'as opened');
  await t.app('scroll', { row: 100 });
  const s = await t.state();
  await t.device.wheel(s.x + 300, s.y + 300, 200, 0);
  await t.wait('the columns scroll', s => s.offsetX > 10, ['offsetX']);
  await compareBounds(t, 'scrolled');
  await t.set({ Zoom: 1.5 });
  await t.wait('the zoom is set', s => s.zoom === 1.5, ['zoom']);
  await compareBounds(t, 'at zoom 1.5');
});

check('a11y.tree', 'the element at a point of the screen is the cell that is drawn there', ['cells'], async t => {
  await t.scene();
  await inside(t);
  for (const [row, column, text] of [[0, 'Name', personName(0)], [4, 'Name', personName(4)], [2, 'Department', null]]) {
    const at = await t.cell(row, column);
    const node = await t.device.driver.call('at', { x: at.cx, y: at.cy });
    const expected = text ?? (await t.values(column, row, 1))[0];
    t.equal(node.name, expected, `the element at ${column} of row ${row}`);
  }
});

check('a11y.tree', 'the table patterns tell its size, the place of a cell and its header', ['cells'], async t => {
  await t.scene({ rows: 250 });
  await inside(t);
  const grid = await gridNode(t);
  t.equal([grid.rows, grid.columns], [250, 7], 'rows and columns');
  const cell = await find(t, personName(3));
  t.equal([cell.row, cell.column], [3, 1], 'the place of the cell');
  t.equal((await t.device.act(cell, 'headers')).map(h => h.name.split(',')[0]), ['Name'], 'the header of the cell');
  // A cell that is not on the screen is there by position
  const far = await t.device.act(await gridNode(t), 'item', { row: 200, column: 1 });
  t.equal([far.name, far.offscreen], [personName(200), true], 'a cell below the last one shown');
});

check('a11y.tree', 'check boxes, the sorted header, the selected row and the open editor say what they are', ['cells'], async t => {
  await t.scene({ rows: 10 });
  const boxes = (await inside(t)).filter(n => n.patterns.includes('Toggle'));
  t.equal(boxes.length, 10, 'elements with a check mark');
  t.equal(boxes.map(b => String(b.checked)), (await t.values('Active', 0, 10)).map(v => String(/true|yes|✓/i.test(v))), 'their states');
  await t.press(await t.header('Name'));
  await t.event('SortChanged');
  await until('the header says it is sorted', async () => (await t.device.tree(GRID)).some(n => n.role === 'HeaderItem' && n.name.startsWith('Name') && /ascending/i.test(n.status)))
    .catch(async e => { throw new Aborted(`${e.message}; headers ${JSON.stringify((await t.device.tree(GRID)).filter(n => n.role === 'HeaderItem').map(n => [n.name, n.status]))}`); });
  const name = (await t.values('Name', 2, 1))[0];
  await t.press(await t.cell(2, 'Name'));
  await t.wait('the row is selected', s => s.selectedRows[0] === 2, ['selectedRows']);
  await find(t, name, n => n.selected);
  t.equal((await t.device.tree(GRID)).filter(n => n.row !== undefined && n.row !== 2 && n.selected).map(brief), [], 'other selected cells');
  await t.edit(2, 'Name');
  const editor = await until('a text box for the editor', async () => (await t.device.tree(GRID)).find(n => n.role === 'Edit'));
  t.equal([editor.name, editor.value], ['Name', name], 'the editor');
});

check('a11y.identity', 'a cell and a header stay the same elements through a filter and a scroll', ['cells'], async t => {
  await t.scene({ rows: 200, ShowFilterRow: true });
  const cell = await find(t, personName(8)), header = await find(t, 'Department', n => n.role === 'HeaderItem');
  await t.press(await t.region('FilterRowCell', { column: 'Name' }));
  await t.device.type('Ada');
  await t.wait('the rows are filtered', s => s.rows === 25, ['rows']);
  await t.still();
  const filtered = await find(t, personName(8), n => Math.abs(n.y - cell.y) > 10);
  t.equal(filtered.id, cell.id, 'the cell after a filter');
  await t.app('scroll', { row: 4 });
  await t.still();
  await t.app('scroll', { row: 0 });
  await t.still();
  t.equal((await find(t, personName(8))).id, cell.id, 'the cell after a scroll');
  t.equal((await find(t, 'Department', n => n.role === 'HeaderItem')).id, header.id, 'the header');
  t.equal((await t.device.act(cell, 'again')).name, personName(8), 'the element a client kept from the start');
});

check('a11y.actions', 'a value is set, a check box toggled, a row selected', ['cells'], async t => {
  await t.scene({ rows: 20, GridSelectionMode: 'Multiple' });
  await t.device.act(await find(t, personName(2)), 'set-value', { text: 'Ada Lovelace' });
  t.equal((await t.event('CellValueChanged')).new, 'Ada Lovelace', 'the new value');
  const box = (await inside(t)).find(n => n.patterns.includes('Toggle'));
  await t.device.act(box, 'toggle');
  await t.event('CellValueChanged', e => e.column === 'Active');
  await until('the check box says so', async () => (await t.device.act(box, 'again')).checked !== box.checked);
  await t.device.act(await find(t, personName(5)), 'select');
  await t.wait('the row is selected', s => s.selectedRows.length === 1 && s.selectedRows[0] === 5, ['selectedRows']);
});

check('a11y.actions', 'a group collapses and expands', ['cells'], async t => {
  await t.scene({ GroupBy: 'Department' });
  const group = await until('the first group', async () => (await t.device.tree(GRID)).find(n => n.expanded === 'Expanded' && /Design/.test(n.name)));
  await t.device.act(group, 'collapse');
  await t.wait('its rows go', s => s.rows === 85, ['rows']);
  await until('the group says so', async () => (await t.device.act(group, 'again')).expanded === 'Collapsed');
  await t.device.act(group, 'expand');
  await t.wait('its rows are back', s => s.rows === 105, ['rows']);
});

check('a11y.actions', 'the table scrolls by a page, and a cell below comes into view', ['cells'], async t => {
  await t.scene({ rows: 500 });
  await inside(t);
  const grid = await gridNode(t);
  await t.device.act(grid, 'page-down');
  const down = await t.wait('the rows scroll', s => s.offsetY > 200, ['offsetY']);
  t.ok(down.offsetY < down.height, `one page is ${down.offsetY}`);
  await t.still();
  await t.device.act(grid, 'page-up');
  await t.wait('and back', s => s.offsetY === 0, ['offsetY']);
  const far = await t.device.act(grid, 'item', { row: 300, column: 1 });
  await t.device.act(far, 'scroll-into-view');
  await t.still();
  const shown = await t.device.act(far, 'again');
  t.equal([shown.name, shown.offscreen], [personName(300), false], 'the cell');
  const place = await t.cell(300, 'Name');
  t.near(shown.y, place.y, 1, 'its place');
});

check('a11y.focus', 'each key tells a listening client the new current cell once, and the focused element is that cell', ['cells', 'hardwareKeys'], async t => {
  await t.scene({ EditTriggers: 'None' });
  await inside(t);
  await t.device.listen('all');
  await t.press(await t.cell(1, 'Name'));
  await t.wait('the cell is current', s => s.current?.[0] === 1, ['current']);
  await until('the platform follows', async () => (await t.device.events()).some(e => e.type === 'focus' && e.name === personName(1)));
  await sleep(500);
  for (const [key, row, text] of [['ArrowDown', 2, personName(2)], ['ArrowDown', 3, personName(3)], ['ArrowRight', 3, 'Sales']]) {
    await t.device.events(true);
    await t.device.key(key);
    await until(`${key} tells ${text}`, async () => (await t.device.events()).some(e => (e.type === 'focus' ? e.name : e.type === 'notification' ? e.text : '').includes(text)))
      .catch(async e => { throw new Aborted(`${e.message}; events: ${JSON.stringify((await t.device.events()).map(x => [x.type, x.name, x.text]))}`); });
    await sleep(800); // a second one would come with the grid's own delay of 250 ms
    const told = (await t.device.events()).filter(e => e.type === 'focus' || e.type === 'notification');
    t.equal(told.map(e => e.type === 'focus' ? `focus ${e.name}` : `notification ${e.text}`), [`focus ${text}`], `what ${key} tells`);
    const focused = await t.device.driver.call('focused');
    t.equal([focused.name, focused.row], [text, row], 'the focused element');
  }
});

check('a11y.focus', 'assistive technology moves the focus to a cell, and the grid takes the keyboard', ['cells', 'hardwareKeys'], async t => {
  await t.scene({ EditTriggers: 'F2Key' });
  const before = await t.app('element', { name: 'Before' });
  await t.device.click(before.cx, before.cy);
  await t.wait('the button has the keyboard', s => s.focused === 'Before', ['focused']);
  await t.device.act(await find(t, personName(4)), 'focus');
  await t.wait('the cell is current and the grid has the keyboard', s => s.current?.[0] === 4 && s.current[1] === 1 && s.gridHasFocus, ['current', 'focused', 'gridHasFocus']);
  await t.device.key('ArrowDown');
  await t.wait('the next key goes on from there', s => s.current[0] === 5, ['current']);
});

check('a11y.announce', 'an edit is announced when it starts and when it ends', ['cells', 'hardwareKeys'], async t => {
  await t.scene({ EditTriggers: 'F2Key' });
  await t.press(await t.cell(2, 'Name'));
  await t.wait('the cell is current', s => s.current?.[0] === 2, ['current']);
  await t.device.announcements();
  const said = [];
  const collect = async test => until(`it is announced (${test})`, async () => { said.push(...await t.device.announcements()); return said.some(x => test.test(x)); })
    .catch(e => { throw new Aborted(`${e.message}; announced: ${JSON.stringify(said)}`); });
  await t.device.key('F2');
  await collect(/^Editing/);
  await t.device.key('Escape');
  await collect(/ended/);
  await sleep(800);
  said.push(...await t.device.announcements());
  t.equal(said.filter(x => /ended/.test(x)).length, 1, `ends of the edit in ${JSON.stringify(said)}`);
});

check('a11y.tree-grid', 'nodes tell their level and state, and open and close by their pattern', ['cells'], async t => {
  await t.scene({ source: 'folders' });
  const rows = (await t.state()).rows;
  const node = await until('a closed node of the first level', async () => (await t.device.tree(GRID)).find(n => n.expanded === 'Collapsed' && n.level === 1));
  await t.device.act(node, 'expand');
  await t.event('NodeExpanded');
  await t.wait('its children are shown', s => s.rows > rows, ['rows']);
  await until('the node says so', async () => (await t.device.act(node, 'again')).expanded === 'Expanded');
  await until('children on the second level', async () => (await t.device.tree(GRID)).some(n => n.level === 2));
  await t.device.act(node, 'collapse');
  await t.event('NodeCollapsed');
  await t.wait('they go', s => s.rows === rows, ['rows']);
});

check('a11y.off', 'switched off the grid has no elements inside, and switched on again it has them', ['cells'], async t => {
  await t.scene({ AccessibilityTreeMode: 'Off' });
  t.equal((await t.device.tree(GRID)).filter(n => n.name === personName(2)).length, 0, 'cells while it is off');
  await t.set({ AccessibilityTreeMode: 'Auto' });
  await find(t, personName(2));
});

check('text.ime', 'characters outside the basic plane are typed and deleted whole', ['keyboard'], async t => {
  await t.scene();
  await t.edit(1, 'Name');
  await t.device.selectAll();
  await t.device.type('𠮷野😀'); // two units each for the first and the last
  await t.wait('all three are there', s => s.text === '𠮷野😀' && s.caret === 5, ['text', 'caret']);
  for (const left of ['𠮷野', '𠮷', '']) {
    await t.device.key('Backspace');
    await t.wait(`a delete leaves '${left}'`, s => s.text === left, ['text', 'caret']);
  }
  await t.device.key('Escape');
});

check('a11y.speech', 'Narrator reads the grid', [], async () => {
  throw new Unavailable('Narrator was not tried: starting it changes what the user of the virtual machine sees and hears, and the machine was never free. The element tree, the actions and the events are checked instead');
});
