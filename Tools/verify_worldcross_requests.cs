using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using VividUnity;

public static class VerifyWorldcrossRequests
{
    static int assertions, reads;
    static ulong resultLobby;
    static uint response = 1;
    static bool resultFailed, resultAvailable = true;
    static readonly List<ulong> left = new List<ulong>();
    static readonly BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool ok, string message)
    {
        assertions++;
        if (!ok) throw new Exception(message);
    }
    static void Set(WorldcrossSteam steam, string name, object value)
        => typeof(WorldcrossSteam).GetField(name, flags).SetValue(steam, value);
    static void Dispatch(WorldcrossSteam steam, ulong handle, int type)
        => typeof(WorldcrossSteam).GetMethod("DispatchCompletion", flags)
            .Invoke(steam, new object[] {handle, type, 100d});
    static bool Read(int pipe, ulong handle, IntPtr buffer, int size, int type, out bool failed)
    {
        reads++;
        for (int i = 0; i < size; i++) Marshal.WriteByte(buffer, i, 0);
        if (type == 513) {
            Marshal.WriteInt32(buffer, (int)response);
            Marshal.WriteInt64(buffer, 8, unchecked((long)resultLobby));
        }
        else if (type == 504) {
            Marshal.WriteInt64(buffer, unchecked((long)resultLobby));
            Marshal.WriteInt32(buffer, 16, (int)response);
        }
        failed = resultFailed;
        return resultAvailable;
    }
    static void Cancel(WorldcrossSteam steam, ulong handle, int type)
    {
        Set(steam, "pending", handle); Set(steam, "pendingType", type);
        steam.Leave();
        Check(!steam.Busy, "cancellation clears busy");
    }
    public static void Main()
    {
        try {
            var state = new WorldcrossState {localId = 1};
            var steam = new WorldcrossSteam(state);
            var field = typeof(WorldcrossSteam).GetField("callResult", flags);
            field.SetValue(steam, Delegate.CreateDelegate(field.FieldType,
                typeof(VerifyWorldcrossRequests).GetMethod("Read", BindingFlags.Static | BindingFlags.NonPublic)));
            Set(steam, "leaveLobby", new Action<IntPtr,ulong>((ptr, lobby) => left.Add(lobby)));
            Cancel(steam, 100, 513);
            state.lobbyId = 900;
            Set(steam, "pending", 200UL); Set(steam, "pendingType", 504);
            Set(steam, "pendingLobby", 800UL);
            resultLobby = 700;
            Dispatch(steam, 100, 504);
            Check(reads == 0, "wrong callback type cannot consume cancelled request");
            Dispatch(steam, 100, 513);
            Check(left.Count == 1 && left[0] == 700, "late successful creation is left");
            Check(state.lobbyId == 900 && steam.Busy, "late creation preserves current lobby and request");
            Dispatch(steam, 100, 513);
            Check(reads == 1 && left.Count == 1, "duplicate completion is ignored");
            Cancel(steam, 200, 504);
            resultLobby = 800;
            Dispatch(steam, 200, 504);
            Check(left.Count == 2 && left[1] == 800, "late successful join is left");
            Cancel(steam, 300, 504);
            state.lobbyId = 800;
            Dispatch(steam, 300, 504);
            Check(left.Count == 2, "late result cannot leave active lobby");
            Cancel(steam, 400, 504);
            Set(steam, "pending", 500UL); Set(steam, "pendingType", 504);
            Set(steam, "pendingLobby", 800UL);
            Dispatch(steam, 400, 504);
            Check(left.Count == 2 && steam.Busy, "late result cannot leave lobby being retried");
            Cancel(steam, 500, 504);
            response = 2;
            Dispatch(steam, 500, 504);
            Check(left.Count == 2, "failed join has no membership to leave");
            Cancel(steam, 600, 513);
            response = 1; resultFailed = true;
            Dispatch(steam, 600, 513);
            Check(left.Count == 2, "transport failure cannot leave arbitrary lobby");
            Cancel(steam, 700, 510);
            resultFailed = false;
            Dispatch(steam, 700, 510);
            Check(left.Count == 2 && !steam.Busy, "cancelled search cannot start a join");
            Cancel(steam, 800, 513);
            resultAvailable = false;
            Dispatch(steam, 800, 513);
            Check(left.Count == 2, "missing call result cannot leave arbitrary lobby");
            Check(steam.Error == "", "cancelled request does not overwrite new request errors");
            Console.WriteLine("PASS: " + assertions + " Worldcross request lifecycle assertions; no native Steam calls.");
        }
        catch (Exception e) { Console.WriteLine("FAIL: " + e); Environment.ExitCode = 1; }
    }
}
