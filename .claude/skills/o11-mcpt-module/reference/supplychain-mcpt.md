# SupplyChain_MCPT: worked examples

Read from the module on 2026-12-14 (published version 258930). Use these as the closest example when building a new tool.

## Tools

| Tool | Folder | Domain call(s) | Scope / assurance | RO / Destr. / Idem. | Notes |
|---|---|---|---|---|---|
| vendor_search | Tools_Vendor | SupplyChain_BL.Vendors_Search(VendorFilter, MaxRecords) | supplychain:vendor:read, Read/L1 | T/F/T | Resolves country (name, ISO2, ISO3), currency (ISO, name), vendorType and statuses (labels, spaces ignored) via _CS static entities; each unknown value gives INVALID_INPUT listing the valid values. limit defaults to 20, clamped to 50. Returns total, returned, vendors[]. |
| vendor_get | Tools_Vendor | SupplyChain_BL.VendorDetails_Get | supplychain:vendor:read, Read/L1 | T/F/T | General info, status, counts and contacts; contact ids feed vendor_contact_save/delete. |
| vendor_contact_types | Tools_Vendor | aggregate on VendorContactType | supplychain:vendor:read, Read/L1 | T/F/T | No arguments (unused ArgumentsJson warning is expected). |
| vendor_contact_save | Tools_Vendor | SupplyChain_BL.VendorContact_Save | supplychain:vendor:update, Write/L2 | F/F/F | Create without contactId, update with it; on update every field is sent (fields not sent are cleared): the description says so. |
| vendor_contact_delete | Tools_Vendor | SupplyChain_BL.VendorContact_Del | supplychain:vendor:update, Write/L2 | F/T/T | Description: "Confirm with the user before calling." |
| vendor_update | Tools_Vendor | SupplyChain_BL.VendorInfo_Get → VendorGeneral_Save | supplychain:vendor:update, Write/L2 | F/F/T | Partial update: `If(Trim(new) = "", current, Trim(new))`. Schema: required vendorId, minProperties 2. Returns the vendor after save. |
| report_list | Tools_Report | Report static entity, site groups, sites (siteName filter, max 100), fiscal years | supplychain:report:read, Read/L1 | T/F/T | Administrator gate (`CheckAdministratorRole(GetUserId())`), as in report_run and report_result. Each report lists needsSiteId, needsFiscalYearId and its parameters as text. |
| report_run | Tools_Report | SupplyChain_Reports.StartReport(ReportId, ReportParameters) | supplychain:report:read, Read/L1 | F/F/F | Validates against the Report's IsSiteRequired / IsFiscalYearRequired. Defaults: year/month = now, countMonths 12. Already running: StartReport returns IsRunningAlready, mapped to status "still running" (no error). |
| report_result | Tools_Report | SupplyChain_Reports.GetRunningReport | supplychain:report:read, Read/L1 | F/F/F | running / finished / none, from the user's newest RunReport row; when finished returns File + FileName, handed out once (the run row is deleted). Canvas laid out on the flow-layout grid (2026-12-14). |

## Typical structures

- `VendorSearchArgs` { query, limit, donorsOnly, country, currency, vendorType, statuses[], externalId }
- `VendorSearchResult` { total, returned, vendors: VendorSearchItem[] }
- `VendorUpdateArgs` { vendorId, name, address, taxIdNumber, notes }, where empty text = unchanged
- `ReportRunArgs` { reportId, siteId, siteGroupId, fiscalYearId, vendorId, minExpiryDate, year, month, countMonths }, where 0/missing = default
- `ReportResultInfo` { status, reportId, fileName, message }

## MCPHub side (MCPHub module, same app)

- `ToolDispatch_Call(AdapterKey, ArgumentsJson, Context)`: the `Split AdapterKey` assign sets Provider and ToolName, then a switch
  on **Provider** (`SupplyChain`, `Approvals`, `System`) calls that provider's `ToolDispatch(ToolName, ArgumentsJson)` and maps all six
  outputs (ResultJson, IsError, ErrorCode, ErrorMessage, File, FileName). Otherwise → `UNKNOWN_TOOL`; AllExceptions → `SYSTEM_ERROR`.
  Since 2026-12-14. Before that, it switched on each tool and called `SupplyChain_MCPT.Tool_<tool>` service actions directly; that is what
  `MCPHub/ModelAPI/03_MCPHub_API_Dispatcher.cs` generated, so don't rerun 03.
- `ToolProviders_GetManifests`: one `GetManifest_<Provider>` + `Append_<Provider> { Provider: "<Provider>", ManifestJson }` pair per provider.
- `Setup_Run` (timer `MCPHub_Setup`): sync manifests → `MCPHub_Core.Tools_SyncManifest`; then
  `Setup_DirectAgentToolset(ClientId "direct-mcp", ToolsetName "SupplyChainTools", AdapterKeyPrefix "SupplyChain.")`, and the same
  for toolsets `Approvals` ("Approvals.") and `System` ("System.").
- Tenancy: the tool catalogue in MCPHub_Core (Tool, ToolScope, Toolset, ToolsetTool, AgentToolsetGrant) is IsMultiTenant = No. A new
  catalogue entity left at Inherited hides tools from users in other tenants (`MCPHub/docs/core-policy.md`, Tenancy).
- Auth: OAuth 2.1 with PKCE (`OAuth_*` actions), bearer tokens are 8 h, refresh chain lasts 30 days, and only the token's SHA-256 hash is stored. Write scope requires AllowWrite at consent.
