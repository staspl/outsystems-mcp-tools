# OutSystems: expressions, lookups, flow layout and JSON resources

Applies to every OutSystems action built or edited here (Service Studio or Model API scripts in
`MCPHub/ModelAPI/`). Decided by the user between 2026-12-07 and 2026-12-14. See also
`outsystems-variable-naming.md` and `outsystems-no-id-constants.md` in this folder.

## Escaped quotes, never Chr(34)

Write a double quote inside a text literal as `""`: `"{""id"":""" + Id + """}"`, not
`"{" + Chr(34) + "id" + Chr(34) + ...`. A lone quote is `""""`. JSON too long for a literal goes into a
resource file. Cleaner for existing modules: `MCPHub/ModelAPI/33_Chr34_To_Escaped_Quotes.cs`.

## Look up one record by key with an aggregate

To find one record by its key, use an aggregate filtered by that key (or a small action around one, such
as MCPHub_Core `Tool_Find`). Don't call a list action and then search its output with ListIndexOf/ListAny.
A list condition that compares with a bare variable named like an attribute of the list's record
resolves to the current row and matches the first row for every key, with no TrueChange warning.

## Readable, compact flows

- Main path straight down. Grid: `X = 2743 + column * 2286`, `Y = 1371 + row * 1829`.
- Short If exits (error Assign + End) go on the If's row, to the right.
- ForEach bodies sit one column right. Exception handlers get their own columns on the Start row.
- Every Assign, If and ForEach has a label.
- No connector may cross another node's icon or label.

`MCPHub/ModelAPI/09_Compact_Flow_Layout.cs` lays out a whole module (probe first). Don't re-lay out an
action someone placed by hand without asking.

## JSON resources are always formatted

Every `.json` resource (tool input schemas) is stored with a 2-space indent, one property and one array
item per line, in ASCII, with a trailing newline. It has the same text as its source file
`MCPHub/resources/<Module>/<tool>.json`. Never one-line or minified JSON.
