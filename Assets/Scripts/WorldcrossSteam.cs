using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace VividUnity
{
    // The original uses lobby chat, not P2P sockets. Never restart or launch Steam here.
    public sealed class WorldcrossSteam : IDisposable
    {
        const string Dll = "steam_api64";
        const uint AppId = 2093940;
        readonly WorldcrossState state;
        IntPtr matchmaking, friends, user, utils;
        int pipe;
        bool initialized;
        ulong pending;
        int pendingType;
        double pendingAt;
        ulong pendingLobby;
        readonly Dictionary<ulong,int> cancelledCalls = new Dictionary<ulong,int>();
        delegate bool CallResult(int pipe, ulong handle, IntPtr buffer, int size, int type, out bool failed);
        CallResult callResult = SteamAPI_ManualDispatch_GetAPICallResult;
        Action<IntPtr,ulong> leaveLobby = SteamAPI_ISteamMatchmaking_LeaveLobby;
        sealed class ReadCall { public int type,size; public double at; public Action<IntPtr,bool> done; }
        readonly Dictionary<ulong,ReadCall> reads = new Dictionary<ulong,ReadCall>();
        readonly Dictionary<ulong,int> loadedAvatars = new Dictionary<ulong,int>();
        internal IntPtr RatingStats => SteamAPI_SteamUserStats_v013();
        internal string PersonaName(ulong id) => Text(SteamAPI_ISteamFriends_GetFriendPersonaName(friends,id));
        public void AddRatingScreenshot(string path)
        {
            if (!Connected) return;
            SteamAPI_ISteamScreenshots_AddScreenshotToLibrary(SteamAPI_SteamScreenshots_v003(),
                Utf8(path),null,1081,1332);
        }
        internal void ReadResult(ulong handle,int type,int size,double time,Action<IntPtr,bool> done)
        {
            if (handle == 0) { done(IntPtr.Zero,true); return; }
            reads.Add(handle,new ReadCall { type=type,size=size,at=time,done=done });
        }
        string oldAppId, oldGameId;
        public bool Busy => pending != 0;
        public string Error { get; private set; } = "";
        public bool Connected => initialized && SteamAPI_ISteamUser_BLoggedOn(user);
        public Action<ulong, int, int, byte[]> Avatar;
        public WorldcrossSteam(WorldcrossState state) { this.state = state; state.Send = Send; }
        public bool Initialize()
        {
            if (initialized) return true;
            try
            {
                if (!SteamAPI_IsSteamRunning()) { Error = "Steam is not running."; return false; }
                oldAppId = Environment.GetEnvironmentVariable("SteamAppId");
                oldGameId = Environment.GetEnvironmentVariable("SteamGameId");
                Environment.SetEnvironmentVariable("SteamAppId", AppId.ToString());
                Environment.SetEnvironmentVariable("SteamGameId", AppId.ToString());
                IntPtr message = Marshal.AllocHGlobal(1024);
                try
                {
                    Marshal.WriteByte(message, 0);
                    initialized = SteamAPI_InitFlat(message) == 0;
                    if (!initialized) {
                        Error = "Steam connection failed.";
                        RestoreEnvironment(); return false;
                    }
                }
                finally { Marshal.FreeHGlobal(message); }
                matchmaking = SteamAPI_SteamMatchmaking_v009();
                friends = SteamAPI_SteamFriends_v017();
                user = SteamAPI_SteamUser_v023();
                utils = SteamAPI_SteamUtils_v010();
                if (matchmaking == IntPtr.Zero || friends == IntPtr.Zero || user == IntPtr.Zero || utils == IntPtr.Zero)
                    throw new InvalidOperationException("Steam interfaces unavailable.");
                pipe = SteamAPI_GetHSteamPipe();
                SteamAPI_ManualDispatch_Init();
                state.localId = SteamAPI_ISteamUser_GetSteamID(user);
                Error = "";
                return true;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is InvalidOperationException || e is BadImageFormatException)
            {
                Error = e.Message; Dispose(); return false;
            }
        }
        void RestoreEnvironment()
        {
            Environment.SetEnvironmentVariable("SteamAppId", oldAppId);
            Environment.SetEnvironmentVariable("SteamGameId", oldGameId);
        }
        public void Host(double time)
        {
            if (Busy || !Initialize() || !Connected || state.lobbyId != 0) return;
            Error = "";
            pending = SteamAPI_ISteamMatchmaking_CreateLobby(matchmaking, 2, 8);
            pendingType = 513; pendingAt = time;
            if (pending == 0) Error = "Could not create lobby.";
        }
        public void Join(string code, double time)
        {
            if (Busy || !Initialize() || !Connected || state.lobbyId != 0) return;
            code = WorldcrossState.NormalizeCode(code);
            if (code.Length != 6) { Error = "Enter a six-character code."; return; }
            Error = "";
            SteamAPI_ISteamMatchmaking_AddRequestLobbyListStringFilter(matchmaking, Utf8("code"), Utf8(code), 0);
            SteamAPI_ISteamMatchmaking_AddRequestLobbyListDistanceFilter(matchmaking, 3);
            pending = SteamAPI_ISteamMatchmaking_RequestLobbyList(matchmaking);
            pendingType = 510; pendingAt = time;
            if (pending == 0) Error = "Could not find lobby.";
        }
        public void Leave()
        {
            CancelPending();
            if (initialized && state.lobbyId != 0) leaveLobby(matchmaking, state.lobbyId);
            loadedAvatars.Clear(); state.Reset();
        }
        void CancelPending()
        {
            if (pending != 0) cancelledCalls[pending] = pendingType;
            pending = 0; pendingLobby = 0;
        }
        void CompleteCancelledCall(ulong handle, int type)
        {
            int size = type == 510 ? 4 : type == 513 ? 16 : 24;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try {
                if (!callResult(pipe, handle, buffer, size, type, out bool failed) || failed) return;
                ulong lobby = 0;
                if (type == 513 && Marshal.ReadInt32(buffer) == 1)
                    lobby = unchecked((ulong)Marshal.ReadInt64(buffer, 8));
                else if (type == 504) {
                    var enter = Marshal.PtrToStructure<LobbyEnter>(buffer);
                    if (enter.response == 1) lobby = enter.lobby;
                }
                // A retry may already be joining the same lobby.
                if (lobby != 0 && lobby != state.lobbyId && lobby != pendingLobby)
                    leaveLobby(matchmaking, lobby);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        void DispatchCompletion(ulong handle, int type, double time)
        {
            if (cancelledCalls.TryGetValue(handle, out int cancelledType) && type == cancelledType) {
                cancelledCalls.Remove(handle);
                CompleteCancelledCall(handle, type);
            }
            else if (handle == pending && type == pendingType) CompleteCall(time);
        }
        public void Send(byte[] packet)
        {
            if (!Connected || state.lobbyId == 0) return;
            if (!SteamAPI_ISteamMatchmaking_SendLobbyChatMsg(matchmaking, state.lobbyId, packet, packet.Length))
                Error = "Could not send lobby message.";
        }
        public void Update(double time)
        {
            if (!initialized) return;
            if (!Connected) {
                bool interrupted = Busy || state.lobbyId != 0;
                CancelPending();
                var failedReads=reads.Values.ToArray(); reads.Clear();
                foreach (var read in failedReads) read.done(IntPtr.Zero,true);
                if (state.lobbyId != 0) state.Reset();
                if (interrupted) Error = "Steam disconnected.";
                return;
            }
            SteamAPI_ManualDispatch_RunFrame(pipe);
            int count = 0;
            while (count++ < 256 && SteamAPI_ManualDispatch_GetNextCallback(pipe, out var message))
            {
                try
                {
                    if (message.id == 703 && message.size >= Marshal.SizeOf<CallCompleted>())
                    {
                        var completed = Marshal.PtrToStructure<CallCompleted>(message.data);
                        DispatchCompletion(completed.handle, completed.type, time);
                        if (reads.TryGetValue(completed.handle,out var read) && completed.type == read.type)
                        {
                            reads.Remove(completed.handle);
                            IntPtr buffer = Marshal.AllocHGlobal(read.size);
                            try
                            {
                                bool ok = SteamAPI_ManualDispatch_GetAPICallResult(pipe,completed.handle,buffer,
                                    read.size,read.type,out bool failed);
                                read.done(buffer,!ok || failed);
                            }
                            finally { Marshal.FreeHGlobal(buffer); }
                        }
                    }
                    // LobbyEnter callbacks have no request handle. The matching call
                    // result above owns entry, so a cancelled request cannot reopen the page.
                    else if (message.id == 505 && message.size >= 17)
                    {
                        ulong lobby = unchecked((ulong)Marshal.ReadInt64(message.data));
                        if (lobby == state.lobbyId)
                            state.code = Text(SteamAPI_ISteamMatchmaking_GetLobbyData(matchmaking, lobby, Utf8("code")));
                    }
                    else if (message.id == 506 && message.size >= Marshal.SizeOf<LobbyChanged>())
                    {
                        var changed = Marshal.PtrToStructure<LobbyChanged>(message.data);
                        if (changed.lobby == state.lobbyId)
                        {
                            RefreshMembers();
                            state.CancelCountdown();
                            if (state.IsHost) state.SendQueue();
                            SendInfo();
                            if (state.Local != null)
                                Send(WorldcrossState.Packet(22, w => { w.Write(state.Local.score); w.Write(state.Local.flag); }));
                        }
                    }
                    else if (message.id == 507 && message.size >= Marshal.SizeOf<LobbyMessage>())
                    {
                        var chat = Marshal.PtrToStructure<LobbyMessage>(message.data);
                        if (chat.lobby == state.lobbyId && chat.kind == 1)
                        {
                            var data = new byte[4096];
                            int size = SteamAPI_ISteamMatchmaking_GetLobbyChatEntry(matchmaking, chat.lobby, (int)chat.index, out ulong sender, data, data.Length, out int kind);
                            if (size > 0 && size <= data.Length && kind == 1)
                            {
                                Array.Resize(ref data, size);
                                state.ownerId = SteamAPI_ISteamMatchmaking_GetLobbyOwner(matchmaking, state.lobbyId);
                                state.Receive(data, sender, time);
                            }
                        }
                    }
                    else if (message.id == 334 && message.size >= Marshal.SizeOf<AvatarLoaded>())
                    {
                        var loaded = Marshal.PtrToStructure<AvatarLoaded>(message.data);
                        LoadAvatar(loaded.user, loaded.image);
                    }
                    else if (message.id == 304 && message.size >= 12) {
                        ulong id = unchecked((ulong)Marshal.ReadInt64(message.data));
                        loadedAvatars.Remove(id);
                        RefreshMembers();
                    }
                }
                finally { SteamAPI_ManualDispatch_FreeLastCallback(pipe); }
            }
            if (pending != 0 && time - pendingAt > 20) { CancelPending(); Error = "Steam request timed out."; }
            foreach (var pair in reads.Where(pair => time-pair.Value.at > 20).ToArray())
            {
                reads.Remove(pair.Key); pair.Value.done(IntPtr.Zero,true);
            }
            state.Tick(time);
        }
        void CompleteCall(double time)
        {
            ulong handle = pending; int type = pendingType; pending = 0; pendingLobby = 0;
            int size = type == 510 ? 4 : type == 513 ? 16 : 24;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (!callResult(pipe, handle, buffer, size, type, out bool failed) || failed)
                { Error = "Steam request failed."; return; }
                if (type == 513)
                {
                    int result = Marshal.ReadInt32(buffer);
                    if (result != 1) { Error = "Could not create lobby (" + result + ")."; return; }
                    ulong lobby = unchecked((ulong)Marshal.ReadInt64(buffer, 8));
                    SteamAPI_ISteamMatchmaking_SetLobbyData(matchmaking, lobby, Utf8("code"), Utf8(WorldcrossState.InviteCode(lobby)));
                    if (state.lobbyId != lobby) Enter(lobby);
                    else state.code = WorldcrossState.InviteCode(lobby);
                }
                else if (type == 510)
                {
                    if (Marshal.ReadInt32(buffer) <= 0) { Error = "Lobby not found."; return; }
                    pendingLobby = SteamAPI_ISteamMatchmaking_GetLobbyByIndex(matchmaking, 0);
                    pending = SteamAPI_ISteamMatchmaking_JoinLobby(matchmaking, pendingLobby);
                    pendingType = 504; pendingAt = time;
                    if (pending == 0) { pendingLobby = 0; Error = "Could not join lobby."; }
                }
                else if (type == 504)
                {
                    var enter = Marshal.PtrToStructure<LobbyEnter>(buffer);
                    if (enter.response != 1) Error = "Could not join lobby (" + enter.response + ").";
                    else if (state.lobbyId != enter.lobby) Enter(enter.lobby);
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        void Enter(ulong lobby)
        {
            state.Reset();
            state.lobbyId = lobby;
            state.code = Text(SteamAPI_ISteamMatchmaking_GetLobbyData(matchmaking, lobby, Utf8("code")));
            RefreshMembers(); SendInfo(); state.Changed?.Invoke();
        }
        public Action SendPlayerInfo;
        void SendInfo() => SendPlayerInfo?.Invoke();
        void RefreshMembers()
        {
            if (state.lobbyId == 0) return;
            state.ownerId = SteamAPI_ISteamMatchmaking_GetLobbyOwner(matchmaking, state.lobbyId);
            var ids = new HashSet<ulong>();
            int count = Math.Min(8, SteamAPI_ISteamMatchmaking_GetNumLobbyMembers(matchmaking, state.lobbyId));
            for (int i = 0; i < count; i++)
            {
                ulong id = SteamAPI_ISteamMatchmaking_GetLobbyMemberByIndex(matchmaking, state.lobbyId, i);
                ids.Add(id);
                var member = state.Member(id);
                bool fresh = member == null;
                if (fresh) { member = new WorldcrossMember { id = id }; state.members.Add(member); }
                member.name = Text(SteamAPI_ISteamFriends_GetFriendPersonaName(friends, id));
                if (fresh) SteamAPI_ISteamFriends_RequestUserInformation(friends,id,false);
                LoadAvatar(id, SteamAPI_ISteamFriends_GetMediumFriendAvatar(friends, id));
            }
            state.members.RemoveAll(m => !ids.Contains(m.id));
            foreach (var id in loadedAvatars.Keys.Where(id => !ids.Contains(id)).ToArray()) loadedAvatars.Remove(id);
            state.Changed?.Invoke();
        }
        void LoadAvatar(ulong id, int image)
        {
            if (state.Member(id)==null || image<0) return;
            if (loadedAvatars.TryGetValue(id,out int previous) && previous==image) return;
            if (image==0) { loadedAvatars[id]=0; Avatar?.Invoke(id,0,0,null); return; }
            if (!SteamAPI_ISteamUtils_GetImageSize(utils, image, out uint width, out uint height) ||
                width == 0 || height == 0 || width > 256 || height > 256) return;
            var bytes = new byte[width * height * 4];
            if (SteamAPI_ISteamUtils_GetImageRGBA(utils, image, bytes, bytes.Length)) {
                loadedAvatars[id]=image;
                Avatar?.Invoke(id, (int)width, (int)height, bytes);
            }
        }
        public void Dispose()
        {
            if (!initialized) return;
            foreach (var read in reads.Values.ToArray()) read.done(IntPtr.Zero,true);
            reads.Clear();
            Leave();
            SteamAPI_Shutdown();
            cancelledCalls.Clear();
            initialized = false;
            RestoreEnvironment();
        }
        static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text + "\0");
        static string Text(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return "";
            var bytes = new List<byte>();
            for (int i = 0; i < 4096; i++) { byte b = Marshal.ReadByte(ptr, i); if (b == 0) break; bytes.Add(b); }
            return Encoding.UTF8.GetString(bytes.ToArray());
        }
        [StructLayout(LayoutKind.Sequential, Pack = 8)] struct Callback { public int user, id; public IntPtr data; public int size; }
        [StructLayout(LayoutKind.Sequential, Pack = 8)] struct LobbyEnter { public ulong lobby; public uint permissions; [MarshalAs(UnmanagedType.I1)] public bool locked; public uint response; }
        [StructLayout(LayoutKind.Sequential, Pack = 8)] struct LobbyChanged { public ulong lobby, user, changer; public uint flags; }
        [StructLayout(LayoutKind.Sequential, Pack = 8)] struct LobbyMessage { public ulong lobby, user; public byte kind; public uint index; }
        [StructLayout(LayoutKind.Sequential, Pack = 8)] struct AvatarLoaded { public ulong user; public int image, width, height; }
        [StructLayout(LayoutKind.Sequential, Pack = 8)] struct CallCompleted { public ulong handle; public int type; public uint size; }
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int SteamAPI_InitFlat(IntPtr errorMessage);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_IsSteamRunning();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern void SteamAPI_Shutdown();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int SteamAPI_GetHSteamPipe();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern void SteamAPI_ManualDispatch_Init();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern void SteamAPI_ManualDispatch_RunFrame(int pipe);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ManualDispatch_GetNextCallback(int pipe, out Callback message);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern void SteamAPI_ManualDispatch_FreeLastCallback(int pipe);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ManualDispatch_GetAPICallResult(int pipe, ulong handle, IntPtr result, int size, int callback, [MarshalAs(UnmanagedType.I1)] out bool failed);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamMatchmaking_v009();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamFriends_v017();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamUser_v023();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamUtils_v010();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamUserStats_v013();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamScreenshots_v003();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern uint SteamAPI_ISteamScreenshots_AddScreenshotToLibrary(IntPtr self,byte[] file,byte[] thumbnail,int width,int height);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ISteamUser_BLoggedOn(IntPtr self);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern ulong SteamAPI_ISteamUser_GetSteamID(IntPtr self);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern ulong SteamAPI_ISteamMatchmaking_CreateLobby(IntPtr self, int type, int maxMembers);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern ulong SteamAPI_ISteamMatchmaking_JoinLobby(IntPtr self, ulong lobby);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern void SteamAPI_ISteamMatchmaking_LeaveLobby(IntPtr self, ulong lobby);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern void SteamAPI_ISteamMatchmaking_AddRequestLobbyListStringFilter(IntPtr self, byte[] key, byte[] value, int comparison);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern void SteamAPI_ISteamMatchmaking_AddRequestLobbyListDistanceFilter(IntPtr self, int distance);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern ulong SteamAPI_ISteamMatchmaking_RequestLobbyList(IntPtr self);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern ulong SteamAPI_ISteamMatchmaking_GetLobbyByIndex(IntPtr self, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int SteamAPI_ISteamMatchmaking_GetNumLobbyMembers(IntPtr self, ulong lobby);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern ulong SteamAPI_ISteamMatchmaking_GetLobbyMemberByIndex(IntPtr self, ulong lobby, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern ulong SteamAPI_ISteamMatchmaking_GetLobbyOwner(IntPtr self, ulong lobby);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SteamAPI_ISteamMatchmaking_GetLobbyData(IntPtr self, ulong lobby, byte[] key);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ISteamMatchmaking_SetLobbyData(IntPtr self, ulong lobby, byte[] key, byte[] value);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ISteamMatchmaking_SendLobbyChatMsg(IntPtr self, ulong lobby, byte[] bytes, int size);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int SteamAPI_ISteamMatchmaking_GetLobbyChatEntry(IntPtr self, ulong lobby, int index, out ulong sender, byte[] buffer, int size, out int kind);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SteamAPI_ISteamFriends_GetFriendPersonaName(IntPtr self, ulong user);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int SteamAPI_ISteamFriends_GetMediumFriendAvatar(IntPtr self, ulong user);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamFriends_RequestUserInformation(IntPtr self, ulong user,
            [MarshalAs(UnmanagedType.I1)] bool nameOnly);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ISteamUtils_GetImageSize(IntPtr self, int image, out uint width, out uint height);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ISteamUtils_GetImageRGBA(IntPtr self, int image, byte[] bytes, int size);
    }
}
