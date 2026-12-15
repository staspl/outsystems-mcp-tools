# Approvals_MCPT: worked examples

Second provider (AdapterKey prefix `Approvals.`, toolset `Approvals`), built 2026-12-14. It calls Approval_BL and reads
Approval_CS. Scripts: `MCPHub/ModelAPI/45`-`48`; schema sources: `MCPHub/resources/Approvals_MCPT/`.

## Tools

| Tool | Domain call(s) | Scope / assurance | RO / Destr. / Idem. | Notes |
|---|---|---|---|---|
| approval_list | Approval_BL.GetApprovalByAssignee; aggregate on Approval per row | approval:request:read, Read/L1 | T/F/T | status `active` (default), `pending`, `completed`, `all`. pageSize defaults to 10, at most 50; page 0 is the first. Each approval lists its options (label, responseTypeId, needsComment). SerializeDefaultValues off, so empty fields (and an empty page's `approvals`) are left out. |
| approval_file_list | Approval_BL.GetApprovalFilesById | approval:request:read, Read/L1 | T/F/T | Files attached to one approval (approvalId from approval_list). |
| approval_response | GetApprovalByAssignee (assigned? still open?) → aggregate on Approval (type) → Approval_BL.Approval_UpdateResponse | approval:request:update, Write/L2 | F/F/F | See below. |

## approval_response: check what the record allows before writing

The approval's ApprovalType decides which responses it offers (the buttons Approval_BL `ProcessOptions` builds) and which
need a comment (types with `WComments` in the identifier, plus Reply):

| ApprovalType | Responses | Comment required for |
|---|---|---|
| ApproveReject | Approve, Reject | none |
| ApproveRejectWComments | Approve, Reject | Reject |
| ApproveWCommentsRejectWComemnts | Approve, Reject | Approve, Reject |
| Reply | Reply | Reply |
| ApproveRejectPartialWComments | Approve, RejectPartial, Reject | RejectPartial, Reject |

Flow: `Valid input?` (an approver response: Approve, Reject, Reply or RejectPartial; Canceled and Undo get their own messages)
→ pre-checks through the BL read action (assigned to me, still open) → `GetApprovalById` (aggregate, ApprovalTypeId) → `Response offered?` →
`Comment given?` (function `ResponseNeedsComment(ApprovalTypeId, ApprovalResponseTypeId)`, also used by approval_list) →
`Approval_UpdateResponse` → `Accepted?` (`Error.Code = 0 and Error.Message = ""`) → result. Refusals before the BL call are
INVALID_INPUT (fix the arguments) or BUSINESS_ERROR (state), so the BL's REST-style `SetStatusCode(400)` paths are not reached.

Lessons:
- The public BL action accepted only Approve and Reject at first; script 46 widened its check to the four approver responses.
  Read the BL's validation before exposing a value in the schema.
- Ids are compared through static records (`Entities.ApprovalType.Reply`), house rule 3. The schema `enum` and the manifest
  text carry the numbers (1, 2, 3, 5), because agents send them.
- The option's `responseTypeId` in approval_list is the value approval_response takes, so an agent never has to guess ids.
- In MCPHub the second provider's references are named `GetToolManifest2` / `ToolDispatch2`, and the reference must be added
  in Manage Dependencies by hand.
