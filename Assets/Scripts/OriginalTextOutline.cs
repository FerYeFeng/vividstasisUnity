using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalTextOutline : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive()) return;
            var original = new List<UIVertex>();
            helper.GetUIVertexStream(original);
            var result = new List<UIVertex>(original.Count * 9);
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    if (x == 0 && y == 0) continue;
                    foreach (var item in original)
                    {
                        var vertex = item;
                        vertex.position += new Vector3(x, y);
                        vertex.color = new Color32(0, 0, 0, vertex.color.a);
                        result.Add(vertex);
                    }
                }
            result.AddRange(original);
            helper.Clear(); helper.AddUIVertexTriangleStream(result);
        }
    }
}
