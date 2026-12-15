# OutSystems: record variables and list building (naming, when not to have a variable, no copy loops, no default assignments)

Applies to every OutSystems action built or edited here (Service Studio or Model API scripts in
`MCPHub/ModelAPI/`). Decided by the user on 2026-12-07; Token_Create in MCPHub_CS is the reference.

## Rule

1. A local variable whose type is an entity or structure is named **exactly like that type**:
   `AgentToken`, `ToolCallAudit`, `VisibleTool`, `VendorFilter`, `IVendorContact`.
   Never generic names such as `Rec`, `Item`, `Token`, `Result`, `Contact`, `Row`.
2. If that name clashes with an aggregate source in the same action (an input parameter or
   local variable `AgentToken` and an aggregate over entity `AgentToken`), keep the variable name and
   rename the **aggregate source** to `Existing<Entity>`: `ExistingAgentToken`, `ExistingTool`.
   The aggregate output is then read as `GetToken.List.Current.ExistingAgentToken.Id`.

```
Token_Revoke(AgentTokenId)
  GetTokenById: source AgentToken aliased ExistingAgentToken
                filter ExistingAgentToken.Id = AgentTokenId
  Assign  AgentToken = GetTokenById.List.Current.ExistingAgentToken
          AgentToken.IsRevoked = True
  UpdateAgentToken(Source = AgentToken)
```

3. **No variable just to build a record for ListAppend.** When the record is only built to be
   appended, fill its attributes directly in ListAppend's Element argument (expanded argument in
   Service Studio) and drop both the variable and the Assign. Keep a
   variable only when it is also used elsewhere (read back later, passed twice, changed in a loop).

```
ToolProviders_GetManifests
  GetManifest_SupplyChain
  ListAppend(List = Manifests,
             Element = { Provider: "SupplyChain", ManifestJson: GetManifest_SupplyChain.ManifestJson })
```

4. **One ListAppendAll instead of ForEach + Assign + ListAppend.** When a loop only maps each row
   of one list into another list, replace the whole loop with a single ListAppendAll whose
   SourceList is mapped attribute by attribute (the mapping dialog in Service Studio). Keep the
   ForEach only when the loop decides per row (If, ListAny/ListIndexOf checks, dedupe), calls
   something per row, or touches anything besides the appended record.

```
Tool_vendor_search
  Vendors_Search
  ListAppendAll(List = VendorSearchResult.Vendors,
                SourceList = Vendors_Search.Vendors mapTo { Id: VendorShortInfo.Id,
                             Number: VendorShortInfo.SequentialNumber, Name: VendorShortInfo.Name, ...,
                             ActivePurchaseOrders: CountActivePurchaseOrders })
```

   Kept as loops (2026-12-07): MCPHub_CS `Tools_ListVisible` (role/channel checks and dedupe),
   `Tools_SyncManifest` (CreateOrUpdate per row), `ChannelIdentity_Delete` (Delete per row).

5. **Don't assign `IsError = False`.** An output parameter `IsError` (Boolean, no default value) is
   already False when the action starts, so the success path doesn't set it; only error paths set
   `IsError = True`. If an Assign would hold nothing else, drop the Assign. Passing a callee's value
   through (`IsError = Tool_x.IsError`) is not covered: that is a real value, keep it.

```
Tool_vendor_search
  ...
  SerializeResult
  Assign "Success": ResultJson = SerializeResult.JSON        // no IsError = False
```

## In Model API scripts

```csharp
loc(a, "AgentToken", E("AgentToken"));                          // not "Rec"
g.AsDatabaseAggregate.CreateSource(E("AgentToken"), "ExistingAgentToken");  // only when it clashes
// rule 3: set List first (it gives Element its type), then a record literal; import OutSystems.Model.Expressions
ap.SetArgumentValue(listAppend.InputParameters.Named("List"), "Manifests");
ap.SetArgumentValue(listAppend.InputParameters.Named("Element"),
    ExpressionDefinition.Parse("{ Provider: \"SupplyChain\", ManifestJson: GetManifest_SupplyChain.ManifestJson }"));
```

```csharp
// rule 4: wire the node into the flow first (the mapping's source and target types come from scope),
// set List, then SourceList as "<list> mapTo { TargetAttr: <path inside one source row>, ... }"
var n = a.CreateNode<IExecuteServerActionNode>("AppendVendors"); n.Action = listAppendAll; // (System) ListAppendAll
prev.Target = n; n.Target = next;
n.SetArgumentValue(listAppendAll.InputParameters.Named("List"), "VendorSearchResult.Vendors");
n.SetArgumentValue(listAppendAll.InputParameters.Named("SourceList"),
    ExpressionDefinition.Parse("Vendors_Search.Vendors mapTo { Id: VendorShortInfo.Id, Name: VendorShortInfo.Name }"));
```

Converters for existing flows: `MCPHub/ModelAPI/07_Inline_ListAppend.cs` (rule 3),
`MCPHub/ModelAPI/08_Loop_To_ListAppendAll.cs` (rule 4) and `MCPHub/ModelAPI/10_Drop_Default_IsError.cs`
(rule 5). Run 08 before 06 (renames) and 07.

Not covered by the rule (leave as they are unless the user says otherwise): input/output
parameters, which are the action's public signature; list variables; simple-type variables
(`Minutes`, `Stage`). If one action needs two records of the same type, ask the user how to name them.
