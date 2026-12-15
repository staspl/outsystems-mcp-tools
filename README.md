# Luvelo MCP Hub: building `<Domain>_MCPT` tool modules with Claude Code

OutSystems 11 MCP Hub on dev.luvelo.org. MCPHub (gateway) dispatches MCP tool calls to tool provider modules
(`SupplyChain_MCPT`, `Approvals_MCPT`, ...). This folder holds what Claude Code needs to build more of them.

## Setup

1. Copy this folder (or at least the files below) and open Claude Code in it.
2. Install the Claude Code plugins `outsystems11-mcp` and `moxie-o11-tools`, and run Service Studio 11.55.100 or later with its MCP server on.
3. Ask, for example: "Create a Patients_MCPT module with a patient_search tool over Patients_BL.Patients_Search". The skill
   `o11-mcpt-module` loads by itself. The rules in `.claude/rules/` apply to every edit.
4. Optional: run `/mcp` to sign in to the `luvelo` server from `.mcp.json` and test the tools as your own user.

## What is here

| Path | What it is |
|---|---|
| `.claude/skills/o11-mcpt-module/SKILL.md` | The how-to: contract, error codes, manifest, workflow for a new provider, pitfalls |
| `.claude/skills/o11-mcpt-module/templates/*.cs` | Model API scripts: `CreateManifest` (skeleton), `AddTool` (one tool), `SyncToolDispatch` (dispatcher) |
| `.claude/skills/o11-mcpt-module/reference/*.md` | Worked examples: SupplyChain_MCPT and Approvals_MCPT |
| `.claude/rules/*.md` | House rules for OutSystems code: naming, no id constants, expressions, flow layout, formatted JSON |
| `MCPHub/docs/*.md` | Architecture: tool module contract, gateway, policy in MCPHub_Core |
| `MCPHub/resources/<Module>/*.json` | Tool input schemas (source of the `<tool>.json` resources) |
| `MCPHub/ModelAPI/NN_*.cs` | Scripts that built the hub, in order: examples, not to rerun blindly (03 is obsolete) |
| `.mcp.json` | MCP client config for the dev endpoint (no secrets) |

Publishing stays with the module owner: Claude merges into Service Studio, and you publish.
