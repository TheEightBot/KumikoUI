# Decision: grouping and hierarchy together in the tree grid

| | |
|---|---|
| Issue | [#469](https://github.com/TheEightBot/KumikoUI/issues/469) (Suite – Tree grid, tracking issue #434) |
| Status | Decided |
| Constrains | #461 (control type), #462 (binding), #468 (saved layout) |

## Decision

**A tree is not grouped.** Adding a group description to a source that shows a hierarchy throws an
`InvalidOperationException` whose message says why and what to do instead. The tree grid has no grouping properties,
no grouping panel and no "Group by this column" command. A saved layout that contains groups loads everything else and
leaves its groups out.

## The options

A hierarchy states one parent for every row. Grouping states a second, derived parent for the same rows. Both claim the
indentation, the chevron, the Left and Right keys and the aggregate rows.

| Option | What the user sees | Why not |
|---|---|---|
| Flatten, then group | Every row under its group's header. A child lands in another group than its parent, so the indentation shows a parent that is somewhere else, or the hierarchy is dropped without saying so. | The screen states a relation that is false. Dropping the hierarchy is a flat grid, which the app can show on purpose. |
| Group the roots only | Group headers above whole trees. | Children are in a group their own values contradict ("Status: Closed" over open children), group counts are ambiguous (roots or all rows?), and grouping by a value only leaves have puts every root under "(Blank)". It looks right for shallow data and misleads for the rest. |
| Group within each sibling set | Group headers at every level, inside every parent. | Two interleaved hierarchies with two kinds of chevron and no keyboard pattern for them: the W3C treegrid pattern has one level per row. |
| **Refuse** | The command is not offered; code that asks gets an exception. | Chosen. |

Grouping the roots is the only other option with a real use (a list of projects by department). An app has it already:
make the department the root level of the data, with a child collection or a parent id. That row then has cells, sorts,
expands and is saved like every other node, and nothing on screen is ambiguous.

## Consequences

**The source.** A source shows either groups or a hierarchy. `AddGroupDescription`, `InsertGroupDescription` and
`SetGroupDescriptions` (with at least one description) throw while it shows a hierarchy, before anything changes; giving
a grouped source a hierarchy throws too, rather than dropping the groups. An exception, not a result value, because the
call is a programming error and the same call is already refused this way when a remote source cannot take a group
description (#359). This is what lets the tree reuse the flattened view that grouping fills: one of them owns it at a time.

**The user interface.** The header menu leaves its grouping commands out, so a user never meets the refusal.

**Summaries.** Group summary rows and the caption summary belong to groups, so a tree has none. Table summary rows work:
every node that matches the filter counts once, whether or not its ancestors are expanded, so collapsing a node does not
change a total. An ancestor that is shown only because a descendant matches is context and is not counted. A total over
each node's own descendants is a separate feature (per-level roll-up summaries, in the complete tier).

**The saved layout.** A captured tree layout has no groups. Applying a layout with groups (saved by a datagrid with the
same columns) restores columns, sorts, filters and the rest and ignores the groups, as unknown columns are ignored. It
does not throw: the layout comes from storage, not from a call the developer can fix.

**Compatibility.** Refusing now leaves every option open. Grouping the roots could be added later behind a property
without changing what existing apps show; taking a misleading behavior away later would break them.

## Follow-up

None beyond the checks above, which are part of #461 and #468.
