// SyncToolDispatch.cs: run in a <Domain>_MCPT module after adding or changing tools (applyModelApiCode, imports ["OutSystems.Model.Logic.Nodes"]).
// 1. Every Tool_* that is still a SERVICE action (AddTool.cs creates them that way) becomes a private SERVER action with the
//    same name, parameters, nodes, canvas positions and connectors (clipboard Copy of each node, then rewired).
// 2. ToolDispatch (service action, the provider's only entry point for MCPHub) is rebuilt with one Switch case per Tool_ server action.
// Verified 2026-12-14 on SupplyChain_MCPT (9 tools, aggregates, ForEach) and Approvals_MCPT. Run with PROBE = true first.
// Parameter/variable default values are NOT copied: check first that the tools have none (DefaultValue.ToString() is empty).
eSpace => {
  bool PROBE = true;
  var provider = "SupplyChain";            // <-- AdapterKey prefix of this module, e.g. "SupplyChain", "Approvals"
  Func<string, string> Q = s => s.Replace('`', '"');
  var log = "";

  Func<OutSystems.Model.Logic.IServiceAction, OutSystems.Model.Logic.IServerAction> ToServer = s => {
    var name = s.Name;
    var sv = eSpace.CreateServerAction(name + "_S");
    sv.Folder = s.Folder; sv.Description = s.Description + " Called by ToolDispatch."; sv.Public = false;
    // parameters cannot be pasted ("clipboard objects cannot be pasted into this target"): recreate them
    foreach (var p in s.InputParameters.ToList()) { var q = sv.CreateInputParameter(p.Name); q.DataType = p.DataType; q.IsMandatory = p.IsMandatory; q.Description = p.Description; }
    foreach (var p in s.OutputParameters.ToList()) { var q = sv.CreateOutputParameter(p.Name); q.DataType = p.DataType; q.Description = p.Description; }
    foreach (var p in s.LocalVariables.ToList()) { var q = sv.CreateLocalVariable(p.Name); q.DataType = p.DataType; q.Description = p.Description; }
    // nodes paste with their content, name and position, but without outgoing connectors
    var map = new Dictionary<object, object>();
    foreach (var n in s.Nodes.ToList()) map[n] = sv.Copy(n);
    Func<object, IActionNode> M = t => (IActionNode)map[t];
    int wired = 0; var other = new List<string>();
    foreach (var kv in map) {
      var a = kv.Key; var b = kv.Value;
      if (a is OutSystems.Model.Logic.Nodes.IStartNode) { var x = (OutSystems.Model.Logic.Nodes.IStartNode)a; if (x.Target != null) { ((OutSystems.Model.Logic.Nodes.IStartNode)b).Target = M(x.Target); wired++; } }
      else if (a is IAssignNode) { var x = (IAssignNode)a; if (x.Target != null) { ((IAssignNode)b).Target = M(x.Target); wired++; } }
      else if (a is IExecuteServerActionNode) { var x = (IExecuteServerActionNode)a; if (x.Target != null) { ((IExecuteServerActionNode)b).Target = M(x.Target); wired++; } }
      else if (a is IJSONSerializeNode) { var x = (IJSONSerializeNode)a; if (x.Target != null) { ((IJSONSerializeNode)b).Target = M(x.Target); wired++; } }
      else if (a is IJSONDeserializeNode) { var x = (IJSONDeserializeNode)a; if (x.Target != null) { ((IJSONDeserializeNode)b).Target = M(x.Target); wired++; } }
      else if (a is IExceptionHandlerNode) { var x = (IExceptionHandlerNode)a; if (x.Target != null) { ((IExceptionHandlerNode)b).Target = M(x.Target); wired++; } }
      else if (a is IAggregateNode) { var x = (IAggregateNode)a; if (x.Target != null) { ((IAggregateNode)b).Target = M(x.Target); wired++; } }
      else if (a is IIfNode) { var x = (IIfNode)a; var y = (IIfNode)b; if (x.TrueTarget != null) { y.TrueTarget = M(x.TrueTarget); wired++; } if (x.FalseTarget != null) { y.FalseTarget = M(x.FalseTarget); wired++; } }
      else if (a is IForEachNode) { var x = (IForEachNode)a; var y = (IForEachNode)b; if (x.Target != null) { y.Target = M(x.Target); wired++; } if (x.CycleTarget != null) { y.CycleTarget = M(x.CycleTarget); wired++; } }
      else if (!(a is OutSystems.Model.Logic.Nodes.IEndNode) && !(a is OutSystems.Model.Logic.Nodes.ICommentNode)) other.Add(a.GetType().Name);
    }
    if (other.Count > 0) throw new Exception(name + ": node types not handled (add a branch above): " + string.Join(",", other));
    log += "\n" + name + ": nodes=" + map.Count + " connectors=" + wired;
    s.Delete();
    sv.Name = name;
    return sv;
  };
  foreach (var s in eSpace.ServiceActions.Where(x => x.Name.StartsWith("Tool_")).ToList()) ToServer(s);
  var tools = eSpace.ServerActions.Where(x => x.Name.StartsWith("Tool_")).OrderBy(x => x.Name).ToList();

  // ToolDispatch(ToolName, ArgumentsJson) -> ResultJson, IsError, ErrorCode, ErrorMessage, File, FileName
  var old = eSpace.ServiceActions.FirstOrDefault(x => x.Name == "ToolDispatch");
  if (old != null) old.Delete();
  Action<object, int, int> P = (o, c, r) => { var n = (IActionNode)o; n.HorizontalPosition = 2743 + c * 2286; n.VerticalPosition = 1371 + r * 1829; };
  var sa = eSpace.CreateServiceAction("ToolDispatch");
  sa.Nodes.ToList().ForEach(x => x.Delete());
  if (tools.Count > 0) sa.Folder = tools[0].Folder;
  sa.Description = "MCPHub entry point of provider " + provider + ": runs tool ToolName (the AdapterKey without '" + provider + ".') with ArgumentsJson. Regenerate with SyncToolDispatch.cs after adding a Tool_ server action.";
  var pTool = sa.CreateInputParameter("ToolName"); pTool.DataType = eSpace.TextType; pTool.IsMandatory = true; pTool.Description = "MCP tool name, e.g. vendor_search.";
  var pArgs = sa.CreateInputParameter("ArgumentsJson"); pArgs.DataType = eSpace.TextType; pArgs.IsMandatory = false; pArgs.Description = "MCP params.arguments as raw JSON.";
  sa.CreateOutputParameter("ResultJson").DataType = eSpace.TextType;
  sa.CreateOutputParameter("IsError").DataType = eSpace.BooleanType;
  sa.CreateOutputParameter("ErrorCode").DataType = eSpace.TextType;
  sa.CreateOutputParameter("ErrorMessage").DataType = eSpace.TextType;
  sa.CreateOutputParameter("File").DataType = eSpace.BinaryDataType;      // same signature in every provider: MCPHub maps all six
  sa.CreateOutputParameter("FileName").DataType = eSpace.TextType;
  var st = sa.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>(); P(st, 0, 0);
  var sw = sa.CreateNode<ISwitchNode>(); P(sw, 0, 1); sw.Label = "ToolName"; st.Target = sw;
  for (int i = 0; i < tools.Count; i++) {
    var t = tools[i]; var name = t.Name.Substring(5);
    var ex = sa.CreateNode<IExecuteServerActionNode>(t.Name); ex.Action = t; P(ex, i, 2);
    ex.SetArgumentValue(t.InputParameters.Named("ArgumentsJson"), "ArgumentsJson");
    var cond = sw.CreateCondition(); cond.SetValue(Q("ToolName = `" + name + "`")); cond.Target = ex; cond.Label = name;   // Target before Label
    var m = sa.CreateNode<IAssignNode>(); P(m, i, 3); m.Label = "Map " + name; ex.Target = m;
    var outs = t.OutputParameters.Select(o => o.Name).ToList();
    foreach (var f in new[] { "ResultJson", "IsError", "ErrorCode", "ErrorMessage", "File", "FileName" }) if (outs.Contains(f)) m.CreateAssignment(f, t.Name + "." + f);
    var e = sa.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>(); P(e, i, 4); m.Target = e;
  }
  var unk = sa.CreateNode<IAssignNode>(); P(unk, tools.Count, 2); unk.Label = "Unknown tool"; sw.OtherwiseTarget = unk;
  unk.CreateAssignment("IsError", "True");
  unk.CreateAssignment("ErrorCode", Q("`UNKNOWN_TOOL`"));
  unk.CreateAssignment("ErrorMessage", Q("`Provider " + provider + " has no tool ` + ToolName + `.`"));
  var ue = sa.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>(); P(ue, tools.Count, 3); unk.Target = ue;
  if (PROBE) throw new Exception("PROBE:" + log + "\nToolDispatch cases: " + string.Join(", ", tools.Select(t => t.Name.Substring(5))));
}
