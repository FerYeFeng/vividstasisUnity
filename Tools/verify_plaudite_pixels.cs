using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// Render the shipped shader into an offscreen WARP texture; no Unity, game or window.
public static class VerifyPlauditePixels
{
    [DllImport("d3d11.dll",CallingConvention=CallingConvention.StdCall)]
    static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr software,uint flags,
        IntPtr levels,uint levelCount,uint sdk,out IntPtr device,out int level,out IntPtr context);
    [DllImport("d3dcompiler_47.dll",CallingConvention=CallingConvention.StdCall)]
    static extern int D3DCompile(byte[] source,UIntPtr length,string name,IntPtr defines,IntPtr includes,
        string entry,string target,uint flags,uint flags2,out IntPtr code,out IntPtr errors);
    [StructLayout(LayoutKind.Sequential)] struct TextureDesc {
        public uint width,height,mips,array,format,samples,quality,usage,bind,cpu,misc;
    }
    [StructLayout(LayoutKind.Sequential)] struct TextureData {
        public IntPtr data; public uint pitch,slicePitch;
    }
    [StructLayout(LayoutKind.Sequential)] struct Mapped {
        public IntPtr data; public uint rowPitch,depthPitch;
    }
    [StructLayout(LayoutKind.Sequential)] struct Viewport {
        public float x,y,width,height,minDepth,maxDepth;
    }
    [StructLayout(LayoutKind.Sequential)] struct SamplerDesc {
        public uint filter,u,v,w; public float bias; public uint anisotropy,comparison;
        public float r,g,b,a,minLod,maxLod;
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr BlobPointer(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate UIntPtr BlobSize(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateTexture(IntPtr self,ref TextureDesc desc,IntPtr data,out IntPtr texture);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateView(IntPtr self,IntPtr texture,IntPtr desc,out IntPtr view);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateShader(IntPtr self,IntPtr data,UIntPtr size,IntPtr linkage,out IntPtr shader);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateSampler(IntPtr self,ref SamplerDesc desc,out IntPtr sampler);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetShader(IntPtr self,IntPtr shader,IntPtr classes,uint count);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetViews(IntPtr self,uint first,uint count,[In] IntPtr[] views);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetTargets(IntPtr self,uint count,[In] IntPtr[] views,IntPtr depth);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void SetViewport(IntPtr self,uint count,ref Viewport viewport);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Topology(IntPtr self,uint topology);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Draw(IntPtr self,uint count,uint first);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Copy(IntPtr self,IntPtr target,IntPtr source);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Map(IntPtr self,IntPtr resource,uint subresource,uint mode,uint flags,out Mapped mapped);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Unmap(IntPtr self,IntPtr resource,uint subresource);
    static T Method<T>(IntPtr instance,int index) where T:class =>
        (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),index*IntPtr.Size),typeof(T));
    static readonly List<IntPtr> owned=new List<IntPtr>();
    static IntPtr Own(IntPtr value) { owned.Add(value); return value; }
    static void Success(int result,string action) {
        if(result<0) Marshal.ThrowExceptionForHR(result);
    }
    static IntPtr Compile(string source,string entry,string target)
    {
        var bytes=Encoding.UTF8.GetBytes(source);
        IntPtr code,errors;
        int result=D3DCompile(bytes,(UIntPtr)bytes.Length,"PlauditePixels",IntPtr.Zero,IntPtr.Zero,
            entry,target,4096,0,out code,out errors);
        try {
            if(result<0) {
                string message=errors==IntPtr.Zero ? "" :
                    Marshal.PtrToStringAnsi(Method<BlobPointer>(errors,3)(errors),
                        (int)Method<BlobSize>(errors,4)(errors).ToUInt64());
                throw new Exception(entry+": "+message);
            }
            return Own(code);
        }
        finally {if(errors!=IntPtr.Zero) Marshal.Release(errors);}
    }
    const int Size=16;
    static IntPtr Texture(IntPtr device,TextureDesc desc,float[] pixels=null)
    {
        var pin=new GCHandle();
        IntPtr initial=IntPtr.Zero;
        try {
            if(pixels!=null) {
                pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
                var data=new TextureData {data=pin.AddrOfPinnedObject(),pitch=Size*16};
                initial=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TextureData)));
                Marshal.StructureToPtr(data,initial,false);
            }
            IntPtr result;
            Success(Method<CreateTexture>(device,5)(device,ref desc,initial,out result),"Create texture");
            return Own(result);
        }
        finally {if(initial!=IntPtr.Zero) Marshal.FreeHGlobal(initial); if(pin.IsAllocated) pin.Free();}
    }
    static string Shader(string path,bool active)
    {
        string source=Regex.Match(File.ReadAllText(path),"CGPROGRAM([\\s\\S]*?)ENDCG").Groups[1].Value;
        source=Regex.Replace(source,"^\\s*#pragma.*$","",RegexOptions.Multiline);
        source=source.Replace("#include \"UnityCG.cginc\"",
            "float4 UnityObjectToClipPos(float4 position) { return position; }");
        source=Regex.Replace(source,@"(?m)^float([234]?) (time|stime|glitchAmp|twist[1-4]|move|tanm|sinm|cosm|fish|uHnoise|aberrationx|aberrationy);",
            match=>{
                string type="float"+match.Groups[1].Value,name=match.Groups[2].Value;
                string value="0";
                if(active&&name=="sinm") value="float3(.2,1,0)";
                if(active&&name=="twist1") value="float4(.5,.5,.4,.35)";
                return "static const "+type+" "+name+" = "+value+";";
            });
        return source+@"
v2f PixelVertex(uint id:SV_VertexID) {
    v2f o;
    o.uv=float2((id<<1)&2,id&2);
    o.vertex=float4(o.uv*float2(2,-2)+float2(-1,1),0,1);
    o.color=float4(1,1,1,1);
    return o;
}";
    }
    public static void Main(string[] args)
    {
        try {
            IntPtr device,context; int level;
            Success(D3D11CreateDevice(IntPtr.Zero,5,IntPtr.Zero,0,IntPtr.Zero,0,7,
                out device,out level,out context),"Create offscreen WARP device");
            Own(device); Own(context);
            var pixels=new float[Size*Size*4];
            for(int y=0;y<Size;y++) for(int x=0;x<Size;x++) {
                int i=(y*Size+x)*4;
                pixels[i]=.1f+.7f*x/(Size-1);
                pixels[i+1]=.1f+.7f*y/(Size-1);
                pixels[i+2]=((x+y)%2==0)?.2f:.6f;
                pixels[i+3]=1;
            }
            var desc=new TextureDesc {width=Size,height=Size,mips=1,array=1,format=2,samples=1,bind=8};
            var input=Texture(device,desc,pixels);
            IntPtr inputView;
            Success(Method<CreateView>(device,7)(device,input,IntPtr.Zero,out inputView),"Create input view"); Own(inputView);
            desc.bind=32;
            var output=Texture(device,desc);
            IntPtr outputView;
            Success(Method<CreateView>(device,9)(device,output,IntPtr.Zero,out outputView),"Create output view"); Own(outputView);
            desc.bind=0; desc.usage=3; desc.cpu=131072;
            var staging=Texture(device,desc);
            var samplerDesc=new SamplerDesc {u=3,v=3,w=3,anisotropy=1,comparison=1,maxLod=float.MaxValue};
            IntPtr sampler;
            Success(Method<CreateSampler>(device,23)(device,ref samplerDesc,out sampler),"Create point sampler"); Own(sampler);
            Method<SetViews>(context,8)(context,0,2,new[] {inputView,inputView});
            Method<SetViews>(context,10)(context,0,2,new[] {sampler,sampler});
            Method<SetTargets>(context,33)(context,1,new[] {outputView},IntPtr.Zero);
            var viewport=new Viewport {width=Size,height=Size,maxDepth=1};
            Method<SetViewport>(context,44)(context,1,ref viewport);
            Method<Topology>(context,24)(context,4);
            string path=Path.Combine(args[0],"Assets/Shaders/Original/shader_supernova_main.shader");
            foreach(bool active in new[] {false,true}) {
                string source=Shader(path,active);
                IntPtr vertex,pixel;
                var vertexCode=Compile(source,"PixelVertex","vs_5_0");
                var pixelCode=Compile(source,"frag","ps_5_0");
                Success(Method<CreateShader>(device,12)(device,Method<BlobPointer>(vertexCode,3)(vertexCode),
                    Method<BlobSize>(vertexCode,4)(vertexCode),IntPtr.Zero,out vertex),"Create vertex shader"); Own(vertex);
                Success(Method<CreateShader>(device,15)(device,Method<BlobPointer>(pixelCode,3)(pixelCode),
                    Method<BlobSize>(pixelCode,4)(pixelCode),IntPtr.Zero,out pixel),"Create pixel shader"); Own(pixel);
                Method<SetShader>(context,11)(context,vertex,IntPtr.Zero,0);
                Method<SetShader>(context,9)(context,pixel,IntPtr.Zero,0);
                Method<Draw>(context,13)(context,3,0);
                Method<Copy>(context,47)(context,staging,output);
                Mapped mapped;
                Success(Method<Map>(context,14)(context,staging,0,1,0,out mapped),"Read pixels");
                int changed=0;
                try {
                    var row=new float[Size*4];
                    for(int y=0;y<Size;y++) {
                        Marshal.Copy(IntPtr.Add(mapped.data,y*(int)mapped.rowPitch),row,0,row.Length);
                        for(int x=0;x<Size;x++) for(int channel=0;channel<4;channel++) {
                            float actual=row[x*4+channel],expected=pixels[(y*Size+x)*4+channel];
                            if(float.IsNaN(actual)||float.IsInfinity(actual))
                                throw new Exception("Plaudite shader produced non-finite pixels.");
                            if(Math.Abs(actual-expected)>.0001) {
                                changed++;
                                if(!active) throw new Exception("Disabled Plaudite deformation changed source pixel "+
                                    x+","+y+" channel "+channel+": "+actual+" vs "+expected);
                            }
                        }
                    }
                }
                finally {Method<Unmap>(context,15)(context,staging,0);}
                if(active&&changed<20) throw new Exception("Active Plaudite deformation must remain visible.");
                Console.WriteLine("PASS: offscreen Plaudite "+(active?"active deformation changes "+changed+" channels":
                    "zero/default deformation preserves all 256 source pixels")+".");
            }
        }
        finally {for(int i=owned.Count-1;i>=0;i--) if(owned[i]!=IntPtr.Zero) Marshal.Release(owned[i]);}
    }
}
