using System.IO;
using System.Linq;
using UnityEngine;
using VividUnity;

public static class FlowchartAuthoring
{
    public static void Build(SceneBindings ui,Transform root)
    {
        var layout=JsonUtility.FromJson<WorldcrossAuthoring.Layout>(
            File.ReadAllText("Assets/StreamingAssets/Flowchart/layout.json"));
        var objects=WorldcrossAuthoring.BuildNodes(layout,ui,root,"Flowchart");
        objects["Flowchart"].transform.SetSiblingIndex(2);
        ui.flowchart=ui.gameObject.AddComponent<OriginalFlowchart>();
        WorldcrossAuthoring.Bind(ui.flowchart,layout,objects);
        var definition=JsonUtility.FromJson<FlowchartDefinition>(
            File.ReadAllText("Assets/StreamingAssets/Flowchart/nodes.json"));
        var edges=definition.nodes.SelectMany(node => node.prerequisites.Select(from => (from,node.id)))
            .Distinct().OrderBy(edge => edge.from).ThenBy(edge => edge.id).ToArray();
        ui.flowchart.edgeFrom=edges.Select(edge => edge.from).ToArray();
        ui.flowchart.edgeTo=edges.Select(edge => edge.id).ToArray();
        ui.flowchart.tileShader=Shader.Find("Vivid/WorldcrossTile");
        ui.flowchart.heatShader=Shader.Find("Vivid/Original/_filter_heathaze_shader");
    }
}
