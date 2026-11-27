using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalResultOutline : BaseMeshEffect
    {
        public Color outlineColor = Color.gray, shadowColor = Color.black;
        public float width = 1;
        public bool drawShadow = true;
        static readonly Vector2[] offsets = {
            new Vector2(-1,-1),new Vector2(0,-1),new Vector2(1,-1),
            new Vector2(-1,1),new Vector2(0,1),new Vector2(1,1),
            new Vector2(-1,0),new Vector2(1,0),Vector2.zero };
        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive()) return;
            var original = new List<UIVertex>();
            helper.GetUIVertexStream(original);
            var output = new List<UIVertex>(original.Count * 18);
            void Copy(Vector2 offset, Color color)
            {
                foreach (var vertex in original) {
                    var copy = vertex;
                    copy.position += new Vector3(offset.x,offset.y,0);
                    color.a = vertex.color.a / 255f;
                    copy.color = color;
                    output.Add(copy);
                }
            }
            if (drawShadow)
                foreach (var offset in offsets) Copy(offset*width+new Vector2(1,-1),shadowColor);
            for (int i=0;i<8;i++) Copy(offsets[i]*width,outlineColor);
            output.AddRange(original);
            helper.Clear();
            helper.AddUIVertexTriangleStream(output);
        }
    }
}
