using System;
using System.Reflection;
using System.Runtime.InteropServices;
using VividUnity;

public static class VerifyWorldcrossInterop
{
    public static void Main()
    {
        try
        {
            Check(IntPtr.Size == 8, "x64 verification process");
            Layout("Callback", 24, "data", 8, "size", 16);
            Layout("LobbyEnter", 24, "response", 16);
            Layout("LobbyChanged", 32, "flags", 24);
            Layout("LobbyMessage", 24, "index", 20);
            Layout("AvatarLoaded", 24, "image", 8, "width", 12, "height", 16);
            Layout("CallCompleted", 16, "type", 8, "size", 12);
            int imports = 0;
            foreach (var method in typeof(WorldcrossSteam).GetMethods(BindingFlags.NonPublic | BindingFlags.Static))
            {
                var import = method.GetCustomAttribute<DllImportAttribute>();
                if (import == null) continue;
                imports++;
                Check(import.CallingConvention == CallingConvention.Cdecl, method.Name + " calling convention");
                if (method.ReturnType == typeof(bool))
                    Check(method.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.I1, method.Name + " native one-byte bool");
                foreach (var parameter in method.GetParameters())
                    if (parameter.ParameterType == typeof(bool).MakeByRefType() || parameter.ParameterType == typeof(bool))
                        Check(parameter.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.I1, method.Name + " native one-byte output bool");
            }
            Check(imports == 37, "all native signatures checked");
            Console.WriteLine("PASS: x64 Steam callback sizes, field offsets and " + imports + " native signatures; Steam was not initialized.");
        }
        catch (Exception error) { Console.WriteLine("FAIL: " + error); Environment.ExitCode = 1; }
    }
    static void Layout(string name, int size, params object[] fields)
    {
        var type = typeof(WorldcrossSteam).GetNestedType(name, BindingFlags.NonPublic);
        Check(type != null && Marshal.SizeOf(type) == size, name + " SDK size");
        for (int i = 0; i < fields.Length; i += 2)
            Check(Marshal.OffsetOf(type, (string)fields[i]).ToInt32() == (int)fields[i + 1], name + "." + fields[i] + " SDK offset");
    }
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
