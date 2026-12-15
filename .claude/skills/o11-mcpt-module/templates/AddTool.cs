// AddTool.cs: run in a <Domain>_MCPT module (applyModelApiCode, imports ["OutSystems.Model.Logic.Nodes"]) once per new tool.
// Creates the Args/Result structures, the <tool>.json schema resource, the private server action Tool_<tool> (full flow on the
// layout grid, exception handlers, no IsError = False) and its Append_ entry in GetToolManifest. Then run SyncToolDispatch.cs.
// Run with PROBE = true first: it throws before saving and returns the validation messages. Save the same schema text as
// MCPHub/resources/<Module>/<tool>.json.
eSpace => {
    bool PROBE = true;
    // ===================== FILL IN =====================
    var provider     = "Widgets";                  // AdapterKey prefix of this module (SupplyChain, Approvals, ...): AdapterKey = provider + "." + toolName
    var toolName     = "widget_search";            // MCP tool name, snake_case, unique across ALL providers
    var title        = "Search widgets";           // short human title
    var description  = "Replace with what the tool does, what it returns, which ids feed which other tools, limits and defaults, and for writes: Confirm ... with the user before calling.";
    var folderName   = "Tools_Widget";             // server action folder for this tool family
    var structFolder = "MCPToolsWidget";           // structure folder
    var argsName     = "WidgetSearchArgs";         // created if missing
    var resultName   = "WidgetSearchResult";       // created if missing; also the name of the action's result variable
    // { Name, NameInJSON, Type }  Type: Text | Integer | LongInteger | Boolean | Decimal | Date | DateTime
    var argAttrs     = new[] { new[] { "Query", "query", "Text" }, new[] { "Limit", "limit", "Integer" } };
    var resultAttrs  = new[] { new[] { "Total", "total", "Integer" }, new[] { "Message", "message", "Text" } };
    // JSON Schema of the arguments. ASCII only. Use ` for every double quote.
    // always formatted: 2-space indent, one property per line, trailing newline (same text as MCPHub/resources/<Module>/<tool>.json)
    var schema       = @"{
  `type`: `object`,
  `properties`: {
    `query`: {
      `type`: `string`,
      `description`: `Text to search`
    },
    `limit`: {
      `type`: `integer`,
      `minimum`: 1,
      `maximum`: 50,
      `default`: 20
    }
  },
  `additionalProperties`: false
}
";
    // OutSystems expressions. Use ` for every double quote.
    var validCondition = "Trim(ParseArgs.Data.Query) <> ``";
    var invalidMessage = "`query is required.`";
    // Manifest flags
    var readOnly     = true;  var destructive = false; var idempotent = true;
    var requiredScope = readOnly ? "Read" : "Write";    // MCPHub token scope
    var assurance     = readOnly ? "L1" : "L2";         // L2 = user was signed in when the token was made
    var oauthScope    = "widgets:widget:read";          // <domain>:<entity>:<read|update>; same scope + title for every tool of one consent
    var oauthTitle    = "Read widgets";
    // ===================================================

    Func<string, string> Q = s => s.Replace('`', '"');
    var listAppend = eSpace.References.Named("(System)").ServerActions.Named("ListAppend");

    // ---- structures ----
    var sFolder = eSpace.Folders.FirstOrDefault(f => f.Name == structFolder)
        ?? eSpace.CreateFolder(OutSystems.Model.Enumerations.ESpaceTreeFolder.Structures, structFolder);
    Action<OutSystems.Model.Data.IStructureAttribute, string> setType = (a, t) => {
        switch (t) {
            case "Text": a.DataType = eSpace.TextType; break;
            case "Integer": a.DataType = eSpace.IntegerType; break;
            case "LongInteger": a.DataType = eSpace.LongIntegerType; break;
            case "Boolean": a.DataType = eSpace.BooleanType; break;
            case "Decimal": a.DataType = eSpace.DecimalType; break;
            case "Date": a.DataType = eSpace.DateType; break;
            case "DateTime": a.DataType = eSpace.DateTimeType; break;
            default: throw new Exception("Unknown type " + t);
        }
    };
    Func<string, string, string[][], OutSystems.Model.Data.IStructure> ensureStruct = (name, desc, attrs) => {
        var s = eSpace.Structures.FirstOrDefault(x => x.Name == name);
        if (s != null) return s;
        s = eSpace.CreateStructure(name);
        s.Description = desc;
        s.Folder = sFolder;
        foreach (var a in attrs) {
            var at = s.CreateAttribute(a[0]);
            setType(at, a[2]);
            at.NameInJSON = a[1];
            at.IsMandatory = false;
        }
        return s;
    };
    var args = ensureStruct(argsName, "Arguments of MCP tool " + toolName + ". Missing: not given / default.", argAttrs);
    var result = ensureStruct(resultName, "Result of MCP tool " + toolName + ".", resultAttrs);

    // ---- input schema resource ----
    var resName = toolName + ".json";
    var oldRes = eSpace.Resources.FirstOrDefault(r => r.Name == resName);
    if (oldRes != null) oldRes.Delete();
    var res = eSpace.CreateResource(Q(schema).Select(c => (byte)c).ToArray(), resName);
    res.Description = "Input schema (JSON Schema) of the MCP tool " + toolName + ", read by GetToolManifest.";

    // ---- Tool_ server action (private; ToolDispatch calls it) ----
    if (eSpace.ServerActions.Any(x => x.Name == "Tool_" + toolName) || eSpace.ServiceActions.Any(x => x.Name == "Tool_" + toolName))
        throw new Exception("Tool_" + toolName + " already exists.");
    var folder = eSpace.Folders.FirstOrDefault(f => f.Name == folderName)
        ?? eSpace.CreateFolder(OutSystems.Model.Enumerations.ESpaceTreeFolder.ServerActions, folderName);
    var sa = eSpace.CreateServerAction("Tool_" + toolName);
    sa.Nodes.ToList().ForEach(x => x.Delete());
    sa.Description = "MCP tool " + toolName + ": " + title + ". Called by ToolDispatch.";
    sa.Public = false;
    sa.Folder = folder;
    // flow-layout grid: main path down column 0, If exit in column 1, exception handlers in columns 2 and 3 on the Start row
    Action<IActionNode, int, int> P = (n, c, r) => { n.HorizontalPosition = 2743 + c * 2286; n.VerticalPosition = 1371 + r * 1829; };
    var pIn = sa.CreateInputParameter("ArgumentsJson");
    pIn.DataType = eSpace.TextType; pIn.IsMandatory = false; pIn.Description = "MCP params.arguments as raw JSON.";
    var stage = sa.CreateLocalVariable("Stage"); stage.DataType = eSpace.TextType;
    var resVar = sa.CreateLocalVariable(resultName); resVar.DataType = result;
    var oJson = sa.CreateOutputParameter("ResultJson"); oJson.DataType = eSpace.TextType;
    var oErr = sa.CreateOutputParameter("IsError"); oErr.DataType = eSpace.BooleanType;
    var oCode = sa.CreateOutputParameter("ErrorCode"); oCode.DataType = eSpace.TextType;
    var oMsg = sa.CreateOutputParameter("ErrorMessage"); oMsg.DataType = eSpace.TextType;

    var start = sa.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>(); P(start, 0, 0);
    var stParse = sa.CreateNode<IAssignNode>(); P(stParse, 0, 1); start.Target = stParse;
    stParse.Label = "Stage parse"; stParse.CreateAssignment("Stage", Q("`parse`"));
    var parse = sa.CreateNode<IJSONDeserializeNode>("ParseArgs"); P(parse, 0, 2); stParse.Target = parse;
    parse.DataType = args;
    parse.SetJSONString(Q("If(Trim(ArgumentsJson) = ``, `{}`, ArgumentsJson)"));
    var valid = sa.CreateNode<IIfNode>(); P(valid, 0, 3); parse.Target = valid;
    valid.Label = "Valid input?"; valid.SetCondition(Q(validCondition));
    var bad = sa.CreateNode<IAssignNode>(); P(bad, 1, 3); valid.FalseTarget = bad;
    bad.Label = "Error INVALID_INPUT";
    bad.CreateAssignment("IsError", "True");
    bad.CreateAssignment("ErrorCode", Q("`INVALID_INPUT`"));
    bad.CreateAssignment("ErrorMessage", Q(invalidMessage));
    var badEnd = sa.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>(); P(badEnd, 1, 4); bad.Target = badEnd;
    var stExec = sa.CreateNode<IAssignNode>(); P(stExec, 0, 4); valid.TrueTarget = stExec;
    stExec.Label = "Stage execute"; stExec.CreateAssignment("Stage", Q("`execute`"));
    // TODO after the run: put the _BL / _CS service action call(s) between "Stage execute" and "Map result" (move the nodes
    // below down one row per call), and replace the placeholder assignment in "Map result" with the real mapping
    // (WidgetSearchResult = ... mapTo {...}). Static ids through Entities.<StaticEntity>.<Record>, never numbers.
    var map = sa.CreateNode<IAssignNode>(); P(map, 0, 5); stExec.Target = map;
    map.Label = "Map result"; map.CreateAssignment("Stage", Q("`map`"));
    var ser = sa.CreateNode<IJSONSerializeNode>("SerializeResult"); P(ser, 0, 6); map.Target = ser;
    ser.SetData(resultName); ser.SerializeDefaultValues = true;   // false leaves empty fields out (Approvals_MCPT does that)
    var ok = sa.CreateNode<IAssignNode>(); P(ok, 0, 7); ser.Target = ok;
    ok.Label = "Success"; ok.CreateAssignment("ResultJson", "SerializeResult.JSON");   // no IsError = False: outputs start False
    var okEnd = sa.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>(); P(okEnd, 0, 8); ok.Target = okEnd;

    var sec = sa.CreateNode<IExceptionHandlerNode>("SecurityException"); P(sec, 2, 0);
    sec.Exception = eSpace.SecurityException;
    var secA = sa.CreateNode<IAssignNode>(); P(secA, 2, 1); sec.Target = secA;
    secA.Label = "Access denied";
    secA.CreateAssignment("IsError", "True");
    secA.CreateAssignment("ErrorCode", Q("`ACCESS_DENIED`"));
    secA.CreateAssignment("ErrorMessage", Q("`Access denied for the current user: ` + SecurityException.ExceptionMessage"));
    var secEnd = sa.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>(); P(secEnd, 2, 2); secA.Target = secEnd;

    var all = sa.CreateNode<IExceptionHandlerNode>("AllExceptions"); P(all, 3, 0);
    all.Exception = eSpace.AllExceptions;
    var allA = sa.CreateNode<IAssignNode>(); P(allA, 3, 1); all.Target = allA;
    allA.Label = "Map error";
    allA.CreateAssignment("IsError", "True");
    allA.CreateAssignment("ErrorCode", Q("If(Stage = `parse`, `INVALID_INPUT`, `BUSINESS_ERROR`)"));
    allA.CreateAssignment("ErrorMessage", Q("If(Stage = `parse`, `ArgumentsJson is not valid for this tool: `, ``) + AllExceptions.ExceptionMessage"));
    var allEnd = sa.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>(); P(allEnd, 3, 2); allA.Target = allEnd;

    // ---- manifest entry: one ListAppend before SerializeManifest ----
    var man = eSpace.ServiceActions.FirstOrDefault(x => x.Name == "GetToolManifest");
    if (man == null) throw new Exception("GetToolManifest not found: run CreateManifest.cs first.");
    var serM = man.Nodes.OfType<IJSONSerializeNode>().Single(n => n.Name == "SerializeManifest");
    // the node that currently flows into SerializeManifest: the last Append_ (or Start in an empty manifest)
    var into = (object)man.Nodes.OfType<IExecuteServerActionNode>().FirstOrDefault(n => object.Equals(n.Target, serM))
        ?? man.Nodes.OfType<OutSystems.Model.Logic.Nodes.IStartNode>().First(n => object.Equals(n.Target, serM));
    var pascal = string.Concat(toolName.Split('_').Select(p => char.ToUpper(p[0]) + p.Substring(1)));
    var app = man.CreateNode<IExecuteServerActionNode>("Append_" + pascal);
    app.Action = listAppend;
    app.SetArgumentValue(listAppend.InputParameters.Named("List"), "Tools");
    Func<string, string> os = s => "\"" + s.Replace("\"", "\"\"") + "\"";
    app.SetArgumentValue(listAppend.InputParameters.Named("Element"),
        "{ Name: " + os(toolName) + ", Title: " + os(title) + ", Description: " + os(description)
        + ", InputSchema: BinaryDataToText(Resources." + resName.Replace('.', '_') + ".Content, \"utf-8\")"
        + ", AdapterKey: " + os(provider + "." + toolName)
        + ", RequiredScope: " + os(requiredScope) + ", RequiredAssurance: " + os(assurance)
        + ", ReadOnly: " + (readOnly ? "True" : "False") + ", Destructive: " + (destructive ? "True" : "False")
        + ", Idempotent: " + (idempotent ? "True" : "False")
        + ", Scope: " + os(oauthScope) + ", ScopeTitle: " + os(oauthTitle) + " }");
    app.HorizontalPosition = serM.HorizontalPosition + 2300; app.VerticalPosition = serM.VerticalPosition - 1400;
    if (into is IExecuteServerActionNode e) e.Target = app; else ((OutSystems.Model.Logic.Nodes.IStartNode)into).Target = app;
    app.Target = serM;
    if (PROBE) throw new Exception("PROBE: Tool_" + toolName + " built; manifest entry Append_" + pascal + ". Set PROBE = false to save.");
}
