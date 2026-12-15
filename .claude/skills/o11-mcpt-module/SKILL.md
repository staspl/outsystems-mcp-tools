---
name: o11-mcpt-module
description: Build, extend or review an OutSystems 11 <Domain>_MCPT module, the MCP tool provider that MCPHub dispatches to (pattern of SupplyChain_MCPT). Use when asked to create a new _MCPT module for a domain (Approvals, Patients, HR...), add or change an MCP tool in one, register a new provider in MCPHub, fix how a tool reports errors to agents, or review an _MCPT module against the pattern. Covers the tool action contract, error codes, manifest and JSON Schema resources, MCPHub dispatch and manifest sync, and three Model API templates verified on this factory.
---

# <Domain>_MCPT modules: MCP tools for MCPHub

An `_MCPT` module turns a domain's existing business logic (`_BL` / `_CS` service actions) into MCP tools
that agents call through MCPHub. It holds **no business logic of its own**: each tool parses JSON
arguments, validates them, calls the domain, maps the result to JSON, and translates every failure
into an error code that an agent can act on.

Reference implementation: **SupplyChain_MCPT** (app *Supply Chain MCP Tools*, dev.luvelo.org), with tools
vendor_search, vendor_get, vendor_contact_types, vendor_contact_save, vendor_contact_delete, vendor_update,
report_list, report_run, report_result. Its per-tool details are in [reference/supplychain-mcpt.md](reference/supplychain-mcpt.md).
Second provider: **Approvals_MCPT** (approval_list, approval_file_list, approval_response), a good example of a
tool that checks what the domain allows before writing: [reference/approvals-mcpt.md](reference/approvals-mcpt.md).

## Before you start

- **Service Studio 11.55.100 or later** with its MCP server on, and the module open (or openable) in it.
- **Claude Code plugins**: `outsystems11-mcp` (skill `servicestudio-mcp-oml`, the Model API contract: read it before
  editing modules) and `moxie-o11-tools` (skills `servicestudio-mcp` for merge/save pitfalls, `flow-layout`,
  `o11-architecture`).
- **This project folder** (MCP.1). Claude Code loads the house rules from `.claude/rules/` automatically.
  The numbered scripts in `MCPHub/ModelAPI/` are worked examples, and the schema sources are in `MCPHub/resources/<Module>/`.
- **Testing**: `.mcp.json` points Claude Code at the MCPHub endpoint (`luvelo` server). On first use, `/mcp` signs you in through OAuth.
- **Publishing**: whoever owns the module publishes it. Never call `omlPublish` unless that person asks.

## House rules (every action in an _MCPT module)

These are the user's rules. The full text is in `.claude/rules/` of this project; follow it when it says more than this summary.

1. **Record variables are named exactly like their type** (`ApprovalListItem`, not `Item`). When the name clashes with
   an aggregate source, alias the source `Existing<Entity>`. *(outsystems-variable-naming.md)*
2. **No variable only to feed ListAppend**: fill Element inline with a record literal. **ListAppendAll + mapTo** instead of
   a ForEach that only copies rows. **Never assign `IsError = False`**: an output starts False. *(outsystems-variable-naming.md)*
3. **Never use constants for ids (important)**: `ApprovalResponseTypeId = Entities.ApprovalResponseType.Approve`, never
   `IntegerToIdentifier(1)` or `1`. For an Integer field, use `IdentifierToInteger(Entities.X.Record)`. Only the JSON schema and the
   manifest text list the numbers, because agents send them. If a record doesn't resolve, fix the reference. *(outsystems-no-id-constants.md)*
4. **Escaped quotes** `""` inside literals, never `Chr(34)`. **Key lookups with an aggregate**, never ListIndexOf over a
   list action. **Compact, labelled flows on the grid.** **JSON resources always formatted** (2-space indent, one property per
   line, trailing newline, same text as `MCPHub/resources/<Module>/<tool>.json`; check the `getResource` base64 before merging).
   *(outsystems-expressions-and-flows.md)*

## 1. How a call flows

```
MCP client ──HTTP──▶ MCPHub  v1/mcp  ── Mcp_HandleRequest
                       │  bearer token → logs the token's user in (tools run AS THAT USER)
                       │  policy from MCPHub_Core: Tool row (synced manifest), toolset, grant, scope, assurance
                       ▼
                     ToolDispatch_Call(AdapterKey, ArgumentsJson)      split "<Provider>.<tool_name>", switch on Provider only
                       ▼
                     <Domain>_MCPT.ToolDispatch(ToolName, ArgumentsJson)   service action, switch on tool name
                       ▼
                     Tool_<tool_name>(ArgumentsJson)                       private server action in the same module
                       → ResultJson | IsError, ErrorCode, ErrorMessage | File, FileName
                       ▼
                     <Domain>_BL / _CS service actions (own security checks: CheckAccess, roles)
```

MCPHub knows providers, not tools: adding a tool to an existing provider changes only the provider module
(Tool_ action, manifest entry, ToolDispatch case) and needs no MCPHub change, only a run of the MCPHub_Setup timer to sync the manifest.
Introduced 2026-12-14. Before that, MCPHub's ToolDispatch_Call had one case per tool and called the `Tool_*` service actions directly.

Manifest sync (no MCPHub code change per tool, but one per *provider*):
`MCPHub_Setup` timer (runs after each MCPHub publish, or Service Center > Timers > Run Now) → `Setup_Run`
→ `ToolProviders_GetManifests` (calls every provider's `GetToolManifest`) → `MCPHub_Core.Tools_SyncManifest`
→ `Setup_DirectAgentToolset` (direct-mcp agent, toolset, grant by AdapterKey prefix).

MCPHub shows `IsError` results to the client as `<ErrorCode>: <ErrorMessage>` with isError true, and a
non-empty `File` as an MCP embedded resource (MIME type from the file name).

## 2. Module layout (naming is part of the contract)

| Element | Convention |
|---|---|
| Module | `<Domain>_MCPT`, **Service** module, in the MCP tools app. References only `_BL`/`_CS`/`_Lib` (never MCPHub). |
| Tool action | **Server** Action `Tool_<tool_name>` (snake_case tool name), `Public = No`, in folder `Tools_<Area>`. |
| Dispatcher | Service Action `ToolDispatch(ToolName, ArgumentsJson)` → `ResultJson, IsError, ErrorCode, ErrorMessage, File, FileName` (same six outputs in every provider). One Switch case per tool plus "Unknown tool" (`UNKNOWN_TOOL`). Generated by [templates/SyncToolDispatch.cs](templates/SyncToolDispatch.cs). Together with `GetToolManifest`, these are the only actions MCPHub references. |
| Arguments | Structure `<ToolPascal>Args`, every attribute `IsMandatory=false`, `NameInJSON` camelCase. Missing JSON field = default value = "not given". |
| Result | Structure `<ToolPascal>Result` (+ item structures such as `VendorSearchItem`), camelCase `NameInJSON`, folder `MCPTools<Area>`. |
| Input schema | Resource `<tool_name>.json` (JSON Schema, `additionalProperties: false`), DeployAction Ignore. |
| Manifest | Service Action `GetToolManifest` → output `ManifestJson` (JSON list of `ToolManifestItem`). One `Append_<ToolPascal>` (System ListAppend) per tool, chained into `SerializeManifest`. |
| AdapterKey | `<Provider>.<tool_name>`. Provider = domain prefix (`SupplyChain`, `Approvals`), and also the MCPHub Switch case and the toolset name. The tool name must be unique **across all providers**: MCP clients see one flat list. |

## 3. The tool action contract

**Signature (identical for every tool, ToolDispatch depends on it):**
- In: `ArgumentsJson` Text, not mandatory (the raw MCP `params.arguments`). Keep it even when the tool takes no arguments; the "Unused Element" warning is expected.
- Out: `ResultJson` Text, `IsError` Boolean, `ErrorCode` Text, `ErrorMessage` Text. A tool that returns a file adds `File` Binary Data and `FileName` Text (the dispatcher then needs those two mapped too).

**Flow (top to bottom, one column):**
1. *(optional)* role gate: `If CheckXxxRole(GetUserId())`, else `ACCESS_DENIED`. Use this only when the domain action does not check security itself.
2. `Stage = "parse"` → JSON Deserialize `ParseArgs` of `If(Trim(ArgumentsJson) = "", "{}", ArgumentsJson)`.
3. `Valid input?`: required fields, ranges, ids not null. On false: `INVALID_INPUT` with a message that names the field and what is expected.
4. Resolve human-friendly values to ids (country name or ISO code to CountryId, status label to Id). An unknown value gives `INVALID_INPUT` that **lists the valid values**.
5. `Stage = "execute"` → call the `_BL` / `_CS` service action(s).
6. `Map result` → JSON Serialize `SerializeResult` → `ResultJson`.
7. Exception handlers: `SecurityException` → `ACCESS_DENIED`; `AllExceptions` → `INVALID_INPUT` when `Stage = "parse"` (bad JSON), otherwise `BUSINESS_ERROR` with the exception message.

**Error codes:**

| Code | Meaning for the agent |
|---|---|
| `INVALID_INPUT` | Fix the arguments and retry. The message says what to fix. |
| `ACCESS_DENIED` | The token's user lacks the role or rights. Do not retry; tell the user. |
| `BUSINESS_ERROR` | The domain refused (validation, state). The message comes from `_BL`. **Expected states are not errors**: when the domain can report them, let it return a flag (e.g. `StartReport.IsRunningAlready`) and map it to a normal result with a status and a next-step message (`"status":"still running"`), as report_run does. |
| `UNKNOWN_TOOL` / `SYSTEM_ERROR` | Raised by MCPHub's dispatcher (no adapter / provider crashed). |

## 4. Manifest entry fields

`{ Name, Title, Description, InputSchema: BinaryDataToText(Resources.<tool>_json.Content, "utf-8"), AdapterKey,
RequiredScope "Read"|"Write", RequiredAssurance "L1"|"L2", ReadOnly, Destructive, Idempotent, Scope, ScopeTitle }`

- **Description** is the prompt the agent reads. Say what the tool does, what it returns, which ids come from
  which other tool ("Use the id with vendor_get"), limits and defaults, and for writes "Confirm … with the user
  before calling". Partial-update semantics must be explicit ("fields left out stay as they are").
- **RequiredScope / RequiredAssurance**: reads use Read/L1. Anything that changes data uses Write/L2 (the token was issued to a signed-in user who allowed write).
- **ReadOnly / Destructive / Idempotent** become MCP tool annotations. Delete is Destructive=True. Start-a-job tools are ReadOnly=False, Idempotent=False.
- **Scope** `<domain>:<entity>:<read|update>` plus **ScopeTitle**, shown on the OAuth consent screen. Group the tools of one consent under the same scope.
- RequiredAssurance is a string on purpose: it keeps MCPHub and _MCPT free of circular references.

**JSON Schema rules:** `type: object`, every property typed, `description` on anything non-obvious, `enum` for closed lists
(statuses, types), `minimum`/`maximum`/`default` for limits, `required` for mandatory fields, `minProperties` for
"at least one field to change", `additionalProperties: false`. The schema and the `Args` structure must agree, name by name.

Schema files are always formatted (house rule 4): what `json.dumps(obj, indent=2) + "\n"` gives, also for a schema with no
properties. The manifest sends the schema as text, so the formatting changes nothing for MCP clients.

**Values that map to domain ids** (response types, statuses): expose only the values the domain's write action accepts,
and check per record what that record offers (the approval's type decides its responses). Read the BL action's own
validation before writing the enum; Approval_BL `Approval_UpdateResponse` refused Reply and Reject Partial until script 46.

## 5. Workflow: new provider module

1. **Create** `<Domain>_MCPT` as a Service module in the MCP tools app. If you clone an existing _MCPT instead, delete
   every copied tool, structure and `<tool>.json` resource, and the references the new domain doesn't use
   (Approvals_MCPT started as a clone with all nine SupplyChain resources).
2. **References**: the domain's `_BL` service actions and structures, and the `_CS` static entities used to resolve values. Nothing from MCPHub.
3. **Skeleton**: run [templates/CreateManifest.cs](templates/CreateManifest.cs) (ToolManifestItem + empty GetToolManifest).
4. **Each tool**: fill in the header of [templates/AddTool.cs](templates/AddTool.cs) and run it. It creates the Args/Result
   structures, the schema resource, `Tool_<name>` with the full flow and handlers, and the manifest entry. Then add the
   domain call between *Stage execute* and *Map result*, and replace the placeholder assignment in *Map result*.
   Always run with a `throw new Exception("PROBE:…")` first: it returns validation messages without saving.
   AddTool creates `Tool_<name>` as a private server action on the layout grid (probe-run on Approvals_MCPT 2026-12-15: no errors). Then run [templates/SyncToolDispatch.cs](templates/SyncToolDispatch.cs)
   (set `provider`, then `PROBE = false`): it regenerates `ToolDispatch` with one case per `Tool_*`. It also converts any `Tool_*` that is still
   a service action (modules built before 2026-12-14) into a server action.
   Write the source schema file `MCPHub/resources/<Module>/<tool>.json` with the same text as the template's `schema`.
5. **Validate** with `getValidationMessages` (errors = 0), `omlMerge`, then save and publish (the user publishes, or `omlPublish` only when asked).
6. **Register in MCPHub** (once per provider; republish MCPHub after):
   - add a reference to `<Domain>_MCPT` with only `GetToolManifest` and `ToolDispatch` (MCPHub renames the second provider's copies `GetToolManifest2` / `ToolDispatch2`);
   - `ToolDispatch_Call`: add a Switch case `Provider = "<Provider>"` → `<Provider>_ToolDispatch` (ToolName, ArgumentsJson) → "Map <Provider>" (all six outputs) → End.
     The `Split AdapterKey` assign at the top sets Provider and ToolName;
   - `ToolProviders_GetManifests`: add a `GetManifest_<Provider>` / `Append_<Provider>` pair;
   - `Setup_Run`: add a `Setup_DirectAgentToolset_<Provider>` call (toolset `<Provider>`, prefix `<Provider>.`), or widen the grant.
     The SupplyChain toolset keeps its historical name `SupplyChainTools`;
   - after a new tool is added to an existing provider: **no MCPHub change**. Publish the provider, then run the MCPHub_Setup timer so the manifest syncs.
   - **Provider `System`** (in MCPHub itself, 2026-12-14): tools that need the token context or MCPHub data live in MCPHub, not in an _MCPT.
     `ToolDispatch_Call` has an optional `Context` input (McpContext, passed by `Mcp_HandleRequest` as `Context_ResolveByHash.Context`) that only
     the System case uses. Pieces: `Tool_<name>` (private server action, folder Tools_System, inputs ArgumentsJson + Context),
     `ToolDispatch_System` (switch on ToolName), `GetToolManifest_System` (local `ToolManifestItem`, inline schema text, no resource),
     toolset `System` with prefix `System.`. First tool: `me_get` (userId, userName, name, email, tenantId, tenantName from Context.UserId/TenantId).
     Adding a System tool: a new Tool_ action, a Switch case in ToolDispatch_System and an Append in GetToolManifest_System, then republish MCPHub.
7. **Test** with a real MCP client: `tools/list` shows the tool with the right annotations. Then for each tool: the happy path,
   a missing or invalid argument (expect `INVALID_INPUT` with a useful message), a user without rights (expect `ACCESS_DENIED`), and the
   domain refusing (expect `BUSINESS_ERROR`).

## 6. Design rules that make tools work well for agents

- **One tool, one intent.** Search/list → get-by-id → change. Return ids so the next tool can use them.
- **Accept what a person would say**: names, ISO codes, labels without spaces (`PendingApproval`). Resolve them inside the tool, and when one is unknown, return the list of valid values.
- **Bound everything**: limits default to 20 and are clamped to 50. Return `total` and `returned` so the agent knows when results are truncated.
- **Writes**: send only the changed fields (`If(Trim(x) = "", current, Trim(x))`). Read the record first, save through the domain's own Save action so its validation runs, and return the record after the save.
- **Long jobs**: use a start tool + result tool pair (report_run / report_result). The start tool returns immediately with how long to wait; starting a job that is already running returns a normal `still running` result (domain output flag), not an error. The result tool returns `running | finished | none` and hands the file out once (deleting the run row), so each run row lives only from start to collection.
- **Files** go out through `File`/`FileName`, never base64 inside ResultJson.
- **Security** is the domain's job: the tool runs as the token's user, so `_BL` checks still apply. Add an explicit role gate only when the domain has none (the audit reports check `CheckAdministratorRole`).

## 7. Pitfalls seen in SupplyChain_MCPT

- **Never match error text by substring** to detect an expected state. Have the domain return a flag
  (`StartReport.IsRunningAlready`) or raise a dedicated User Exception with its own handler.
- **`AllExceptions.LogError = True`** logs every expected business refusal as an error in Service Center. Use a specific handler with LogError off for expected states.
- **`SerializeDefaultValues = True`** sends zeros and empty strings (`"reportId":0` in a finished report_result). Either set the field or leave it out of the Result structure.
- **Run lookup**: SupplyChain_Reports `GetRunningReport` takes the user's newest RunReport row (Id descending, max 1), while `StartReport`
  reuses the user's row per report (CreateOrUpdate on the same Id). That holds as long as every run is collected. A row left behind
  for another report (finished but never collected) with a higher Id is the one report_result answers about.
- **Reading a model**: `getServiceAction` C# export omits aggregate sort direction; use `getSerializedObjectByNameAndType` (`SortDirection`) before judging a sort.
- **Canvas layout**: actions built with `.Below()`/`.ConnectedAbove()` offsets end up bottom-to-top. Place nodes on the flow-layout grid
  (`X = 2743 + c*2286`, `Y = 1371 + r*1829`): main path down column 0, alternatives to the right, branches that share a tail
  (SerializeResult) on one row above it, exception handlers in their own columns on the right.
- **Clone leftovers**: unused references and resources still compile, so only warnings point them out.
- **Model API**: `OutSystems.Model.Logic.Nodes.IFlowNode` does not exist. Find predecessors per node type (`IExecuteServerActionNode.Target`, `IStartNode.Target`).
  Write OutSystems string literals with `""` for a quote. In C#, use a backtick placeholder and `.Replace('`', '"')`. `CreateResource` takes bytes:
  `json.Select(c => (byte)c).ToArray()` (ASCII only; `System.Text`/`System.Convert` are blocked by the sandbox).
  Editing a schema: AddTool deletes and recreates `<tool>.json`. Check that the manifest's `Resources.<tool>_json` reference still validates.
  The Model API cannot read or set a resource's bytes (`IResource` has no `Content`). Read them with `getResource`; to change
  only the content, delete and recreate the resource with the same name, description and deploy action, then set every
  argument whose text contains `Resources.` again from its own text so it binds to the new resource
  (`MCPHub/ModelAPI/45_MCPT_FormatSchemaResources.cs`, verified on SupplyChain_MCPT and Approvals_MCPT).
- **Second provider in MCPHub** (Approval, 2026-12-14): the reference to the second module's `GetToolManifest` is renamed
  `GetToolManifest2` in MCPHub (name clash with SupplyChain_MCPT's), so look it up by that name. The provider must be published
  before MCPHub can reference it, and the reference has to be added in Manage Dependencies (not possible through the Model API).
  For a new Switch case, set `cond.Target` before `cond.Label`. Setting the label first throws.
- **Same-module service action calls are not allowed**: neither a service action nor a server action can call a service action of
  its own module (`A IServiceAction cannot be used as the value for ...Action`). Hence Tool_ are server actions and only
  ToolDispatch / GetToolManifest are service actions.
- **Converting a service action to a server action** (no Convert API): `targetAction.Copy(node)` pastes one node with its content
  (aggregates, assignments, arguments, name, position), but without outgoing connectors. Rewire from the originals, per node type.
  Parameters and local variables cannot be pasted ("clipboard objects cannot be pasted into this target"), so recreate them (DataType, IsMandatory, Description).
  Then `Delete()` the original and rename the copy. `eSpace.Copy(serviceAction)` / `eSpace.Duplicate(x)` only duplicate within the same kind.
  `dynamic` is unavailable (no Microsoft.CSharp binder). `IStartNode`, `IEndNode` and `ICommentNode` are ambiguous with the BusinessProcesses namespace, so fully qualify them
  (`OutSystems.Model.Logic.Nodes.IEndNode`).
  On a referenced action, use `node.Action.InputParameters` (a cast to IServerAction fails on `ReferenceAction`).
- **Mapping lists** (Approvals_MCPT, 2026-12-14): `List mapTo { A: X, B: Y }` and `Record mapTo {...}` work in `CreateAssignment`,
  but a `mapTo` nested inside another `mapTo`, or inside a record literal `{ A: x, Sub: List mapTo {...} }`, throws "Expression Value
  does not support type conversions". For a nested list, loop: ForEach → Assign `ApprovalListItem = Current mapTo {...}`,
  `ApprovalListItem.Options = Current.APIApprovalOptions mapTo {...}` → ListAppend(Element = ApprovalListItem). Here the variable is allowed
  (house rule 2), because the record is built in two steps. Inside the inner mapTo you can still call functions and read outer
  aggregates (`ResponseNeedsComment(GetApprovalById.List.Current.Approval.ApprovalTypeId, ...)`).
- **Static records that seem unresolved**: when a script throws halfway, TrueChange can report `Can't identify 'ApprovalType'`
  for `Entities.ApprovalType.Reply`, because it validated a half-built model. Check with a small probe in the same module before
  you decide the reference is missing. Never fall back to numbers (house rule 3).
- **Editing an existing assignment**: an `IAssignment` has no value setter. Read every `(Variable, Value)` of the Assign, `Delete()`
  them, and create them again in the same order (`MCPHub/ModelAPI/48_Approvals_MCPT_NoIdConstants.cs`). Renaming a local
  variable (`v.Name = ...`) updates every expression that uses it.
- **Reading expression text**: `ToString()` returns `"<text> [Value[...]]"`; cut at the last `" ["` when the text ends with `]`.
  A list conversion (`mapTo`) prints a multi-line description instead of its text, so rebuild it from scratch rather than editing it.
- **Only referenced System actions exist**: `(System).ServerActions.Named("ListRemove")` fails when the module doesn't reference it yet
  (the Model API cannot add references). Design around ListAppend, or add the reference in Service Studio first.
- **Typed ids in Args/Result**: take the identifier type from a referenced signature
  (`bl.ServerActions.Named(x).InputParameters.Named("ApprovalId").DataType`, `bl.Structures.Named(s).Attributes.Named(a).DataType`).
  JSON numbers deserialize into identifiers, and no IntegerToIdentifier mapping is needed.
- **BL actions written for REST** (Approval_BL) call `SetStatusCode(400/401)` on their failure paths. Called inside MCPHub's REST endpoint, these calls
  could change the HTTP status of the MCP reply. Pre-check with a read action (found, assigned, still open) so the tool returns
  its own BUSINESS_ERROR before the BL can reach those paths, and test one refused call end to end.
- **Current tenant**: there is no `GetTenantId()` built-in, and System_BL/TenantSystem_BL have no getter (TenantSwitchById wraps TenantSwitch).
  The tenant a call runs in is `McpContext.TenantId`. For its name, `(System) Tenant` must be ticked directly in Manage Dependencies: an entity
  reached only through an identifier type (indirect) exposes only `Id` and cannot be an aggregate source ("Can't identify 'Tenant'").
- **Model API names** (2026-12-14): `eSpace.CreateFolder(ESpaceTreeFolder.ServerActions, "Tools_X")`; data types are `OutSystems.Model.Types.ITypeSignature`
  (no `IDataType`); a structure can be assigned directly as a variable's DataType; `CreateAssignment("Result.Attr", ...)` works for record attributes.
- **omlMerge timeout with a big script**: the client aborts after 300 s while Service Studio waits in Compare and Merge. Meanwhile `runQuery`
  shows only part of the change (new elements yes, edits to existing flows no) and a new edit session doesn't see the new elements either.
  Don't merge again: ask the user to finish the dialog keeping the agent's version, then verify.
