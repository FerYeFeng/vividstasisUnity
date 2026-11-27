using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EffectGraphic : MaskableGraphic
    {
        public Texture source;
        public Vector2[] points = Array.Empty<Vector2>();
        public Rect uv = new Rect(0, 0, 1, 1);
        public Color[] vertexColors;
        public GmlDraw[] batch;
        public override Texture mainTexture => source != null ? source : Texture2D.whiteTexture;
        static bool CanCullTransparent(GmlDraw command) => command.shader == null &&
            command.blendSource == 5 && command.blendDestination == 10 && command.blendOperation == 0;
        public void Set(GmlDraw command, Texture texture, Material shader)
        {
            // Original shaders and replacement blends can write RGB with zero alpha.
            canvasRenderer.cullTransparentMesh = CanCullTransparent(command);
            bool textureChanged = source != texture;
            source = texture; points = command.points; uv = command.uv;
            batch = null;
            color = command.color; vertexColors = command.colors; material = shader;
            SetVerticesDirty();
            if (textureChanged) SetMaterialDirty();
        }
        public void SetBatch(List<GmlDraw> commands, Texture texture, Material shader)
        {
            canvasRenderer.cullTransparentMesh = CanCullTransparent(commands[0]);
            bool textureChanged = source != texture;
            batch=commands.ToArray(); source=texture; material=shader; color=Color.white;
            SetVerticesDirty();
            if (textureChanged) SetMaterialDirty();
        }
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if(batch!=null) foreach(var command in batch)
                Append(helper,command.points,command.uv,command.color,command.colors);
            else Append(helper,points,uv,color,vertexColors);
        }
        static void Append(VertexHelper helper, Vector2[] vertices, Rect rect, Color tint, Color[] colors)
        {
            if(vertices==null || vertices.Length<3) return;
            int first=helper.currentVertCount;
            for(int i=0;i<vertices.Length;i++)
            {
                var tex = vertices.Length == 4 ? new Vector2(
                    i == 0 || i == 3 ? rect.xMin : rect.xMax,
                    i < 2 ? rect.yMax : rect.yMin) : Vector2.zero;
                helper.AddVert(new Vector3(vertices[i].x,-vertices[i].y),
                    colors!=null && i<colors.Length ? colors[i] : tint,tex);
            }
            for(int i=1;i+1<vertices.Length;i++) helper.AddTriangle(first,first+i,first+i+1);
        }
    }
}
