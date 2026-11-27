using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class SoundscanBackground : MonoBehaviour
    {
        [Serializable] sealed class Room { public Layer[] layers; }
        [Serializable] sealed class Layer { public string LayerName, EffectType; public bool IsVisible; public Parameter[] EffectProperties; }
        [Serializable] sealed class Parameter { public int Kind; public string Name, Value; }
        public RawImage display;
        public Shader boxesShader, stripesShader, contrastShader, colourShader;
        Material boxes, stripes, contrast, colour;
        RenderTexture first, second;
        Room room;
        double began;
        public int Palette;
        void OnEnable()
        {
            began = Time.realtimeSinceStartupAsDouble;
            if (first != null) return;
            room = JsonUtility.FromJson<Room>(File.ReadAllText(Path.Combine(ContentFiles.Root,"Soundscan/room.json")));
            boxes = new Material(boxesShader); stripes = new Material(stripesShader);
            contrast = new Material(contrastShader); colour = new Material(colourShader);
            first = Surface(); second = Surface();
            display.texture = first; display.raycastTarget = false;
        }
        static RenderTexture Surface()
        {
            var image = new RenderTexture(320,180,0,RenderTextureFormat.ARGB32) {filterMode=FilterMode.Point};
            image.Create(); return image;
        }
        void Configure(Material material, string layerName, float elapsed)
        {
            var layer = room.layers.First(item => item.LayerName == layerName);
            foreach (var group in layer.EffectProperties.GroupBy(item => item.Name)) {
                var values = group.ToArray(); var item = values[0];
                if (item.Kind == 2) {
                    var texture = ProfileAssets.Texture(item.Value,0,"Soundscan");
                    OriginalFilterMetadata.ConfigureSampler(layer.EffectType,item.Name,texture);
                    material.SetTexture(item.Name,texture);
                }
                else if (item.Kind == 1) {
                    uint packed = uint.Parse(item.Value.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
                    material.SetColor(item.Name,new Color((packed&255)/255f,((packed>>8)&255)/255f,
                        ((packed>>16)&255)/255f,((packed>>24)&255)/255f));
                }
                else {
                    var numbers = values.Select(value => float.Parse(value.Value,CultureInfo.InvariantCulture)).ToArray();
                    if (numbers.Length > 1) material.SetVector(item.Name,new Vector4(numbers[0],numbers[1],0,0));
                    else material.SetFloat(item.Name,OriginalFilterMetadata.Value(layer.EffectType,item.Name,numbers[0],elapsed));
                }
            }
            material.SetFloat("_GmlSrc",1); material.SetFloat("_GmlDst",0);
            material.SetFloat("gm_pTime",elapsed);
            material.SetFloat("gm_pPreMultiplyAlpha",0);
            material.SetVector("gm_pSurfaceDimensions",new Vector4(320,180,0,0));
            material.SetVector("gm_pSurfaceTexelSize",new Vector4(1f/320,1f/180,0,0));
            material.SetVector("gm_pCamOffset",Vector4.zero);
        }
        void LateUpdate()
        {
            if (first == null) return;
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble-began);
            Configure(boxes,"Backgrounds_3",elapsed); Configure(stripes,"Backgrounds_4",elapsed);
            Graphics.Blit(Texture2D.whiteTexture,first,boxes);
            Graphics.Blit(first,second,stripes);
            Configure(colour,"Background_recolour",elapsed);
            colour.SetFloat("g_Intensity",Palette == 0 ? 0 : 1);
            colour.SetColor("g_TintCol",Palette == 2 ? Color.red : Color.white);
            Graphics.Blit(second,first,colour);
            Configure(contrast,"Background_recontrast",elapsed);
            contrast.SetFloat("g_ContrastBrightness",Palette == 0 ? 1 : .4f);
            Graphics.Blit(first,second,contrast);
            display.texture = second;
        }
        void OnDestroy()
        {
            foreach (var image in new[] {first,second}) if (image != null) { image.Release(); Destroy(image); }
            foreach (var material in new[] {boxes,stripes,contrast,colour}) if (material != null) Destroy(material);
        }
    }
}
