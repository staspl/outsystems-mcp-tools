# OutSystems: never use constants for IDs (important)

Applies to every OutSystems expression built or edited here (Service Studio or Model API scripts in
`MCPHub/ModelAPI/`). Decided by the user on 2026-12-14.

## Rule

Never write a record id as a number. Compare and assign static entity ids through the static
entity's records:

```
ApprovalResponseTypeId = Entities.ApprovalResponseType.Approve          // yes
ApprovalResponseTypeId = IntegerToIdentifier(1)                         // no
ApprovalResponseTypeId = 1                                              // no
```

- Also for mappings to Integer fields: `IdentifierToInteger(Entities.ApprovalResponseType.Reply)`,
  never `3`.
- Also in comments and descriptions inside the module, name the record (`ApprovalType.Reply`)
  rather than its number.
- Tool JSON schemas and manifest texts for agents are the exception: there the ids are the public
  contract, so they list the numbers next to the record names (`1 = Approve`).
- `NullIdentifier()` is not a constant id and stays.
- If `Entities.<StaticEntity>.<Record>` does not resolve in a module, fix the reference (add the
  static entity to the module's references, or refresh the reference) instead of falling back to
  numbers.
