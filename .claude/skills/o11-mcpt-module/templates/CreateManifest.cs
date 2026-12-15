eSpace => {
    // Creates the provider skeleton of a new <Domain>_MCPT module: structure ToolManifestItem and
    // service action GetToolManifest (Start -> SerializeManifest -> Set manifest -> End, empty list).
    // Run once per module, then add tools with AddTool.cs. Fails if they already exist.
    var structName = "ToolManifestItem";
    var actionName = "GetToolManifest";
    Func<string, string> Q = s => s.Replace('`', '"');

    if (eSpace.Structures.Any(s => s.Name == structName) || eSpace.ServiceActions.Any(a => a.Name == actionName))
        throw new Exception(structName + " or " + actionName + " already exists: this module already has a manifest.");

    var item = eSpace.CreateStructure(structName);
    item.Description = "Tool definition published to MCPHub by GetToolManifest.";
    foreach (var a in new[] {
        new[] { "Name", "name", "Text" }, new[] { "Title", "title", "Text" }, new[] { "Description", "description", "Text" },
        new[] { "InputSchema", "inputSchema", "Text" }, new[] { "AdapterKey", "adapterKey", "Text" },
        new[] { "RequiredScope", "requiredScope", "Text" }, new[] { "RequiredAssurance", "requiredAssurance", "Text" },
        new[] { "ReadOnly", "readOnly", "Boolean" }, new[] { "Destructive", "destructive", "Boolean" },
        new[] { "Idempotent", "idempotent", "Boolean" }, new[] { "Scope", "scope", "Text" }, new[] { "ScopeTitle", "scopeTitle", "Text" } }) {
        var at = item.CreateAttribute(a[0]);
        at.DataType = a[2] == "Boolean" ? eSpace.BooleanType : eSpace.TextType;
        at.NameInJSON = a[1];
        at.IsMandatory = false;
    }

    var man = eSpace.CreateServiceAction(actionName);
    man.Nodes.ToList().ForEach(x => x.Delete());
    man.Description = "MCP tool definitions of this module, as JSON array (synced into MCPHub Tool). Each tool's input schema is the resource <tool>.json.";
    var tools = man.CreateLocalVariable("Tools");
    tools.DataType = eSpace.GetOrCreateListType(item);
    var outP = man.CreateOutputParameter("ManifestJson");
    outP.DataType = eSpace.TextType;

    var start = man.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    start.HorizontalPosition = 3340; start.VerticalPosition = 800;
    var ser = man.CreateNode<IJSONSerializeNode>("SerializeManifest").ConnectedBelow(start, 4400);
    ser.SetData("Tools");
    ser.SerializeDefaultValues = true;
    var set = man.CreateNode<IAssignNode>().ConnectedBelow(ser, 1400);
    set.Label = "Set manifest";
    set.CreateAssignment("ManifestJson", "SerializeManifest.JSON");
    man.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(set, 1400);
}
