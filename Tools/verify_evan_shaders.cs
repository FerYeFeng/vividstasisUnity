using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

public static class VerifyEvanShaders
{
    [DllImport("d3dcompiler_47.dll", CallingConvention=CallingConvention.StdCall)]
    static extern int D3DCompile(byte[] source, UIntPtr length, string name, IntPtr defines,
        IntPtr includes, string entry, string target, uint flags, uint flags2, out IntPtr code, out IntPtr errors);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate IntPtr GetBufferPointer(IntPtr blob);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate UIntPtr GetBufferSize(IntPtr blob);
    static string Diagnostics(IntPtr blob)
    {
        if (blob==IntPtr.Zero) return "";
        IntPtr table=Marshal.ReadIntPtr(blob);
        var pointer=(GetBufferPointer)Marshal.GetDelegateForFunctionPointer(
            Marshal.ReadIntPtr(table,3*IntPtr.Size),typeof(GetBufferPointer));
        var size=(GetBufferSize)Marshal.GetDelegateForFunctionPointer(
            Marshal.ReadIntPtr(table,4*IntPtr.Size),typeof(GetBufferSize));
        return Marshal.PtrToStringAnsi(pointer(blob),(int)size(blob).ToUInt64());
    }
    public static void Main(string[] args)
    {
        string[] names = {
            "_filter_hue_shader", "_filter_edgedetect_shader", "_filter_posterise_shader",
            "_filter_colour_balance_shader", "_filter_zoom_blur_shader", "_filter_underwater_shader",
            "_filter_contrast_shader", "_filter_colourise_shader", "_filter_old_film_shader",
            "_filter_large_blur_shader", "_filter_twirl_distort_shader",
            "shader_unraveling_main", "shader_supernova_main", "shader_ram_main"
        };
        foreach (string name in names)
        {
            string source=File.ReadAllText(Path.Combine(args[0],"Assets/Shaders/Original",name+".shader"));
            string hlsl=Regex.Match(source,"CGPROGRAM([\\s\\S]*?)ENDCG").Groups[1].Value;
            hlsl=Regex.Replace(hlsl,"^\\s*#pragma.*$","",RegexOptions.Multiline);
            hlsl=hlsl.Replace("#include \"UnityCG.cginc\"",
                "float4 UnityObjectToClipPos(float4 position) { return position; }");
            byte[] bytes=Encoding.UTF8.GetBytes(hlsl);
            foreach (string entry in new[] {"vert","frag"})
            {
                IntPtr code,errors;
                int result=D3DCompile(bytes,(UIntPtr)bytes.Length,name,IntPtr.Zero,IntPtr.Zero,
                    entry,entry=="vert" ? "vs_5_0" : "ps_5_0",4096,0,out code,out errors);
                try {
                    if (result<0) throw new Exception(name+" "+entry+": "+Diagnostics(errors));
                }
                finally {
                    if (code!=IntPtr.Zero) Marshal.Release(code);
                    if (errors!=IntPtr.Zero) Marshal.Release(errors);
                }
            }
            Console.WriteLine("PASS: "+name+" vertex and fragment compile with Direct3D; no Unity or game launch.");
        }
    }
}
