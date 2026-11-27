using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace VividUnity
{
    public sealed class RatingLeaderboardEntry
    {
        public ulong user;
        public string name;
        public int score, rank;
        public double timestamp;
    }
    public sealed class RatingLeaderboard
    {
        const string Dll = "steam_api64";
        readonly WorldcrossSteam steam;
        readonly Func<double> time;
        readonly HashSet<ulong> blacklist;
        public readonly List<RatingLeaderboardEntry> global = new List<RatingLeaderboardEntry>();
        public readonly List<RatingLeaderboardEntry> friends = new List<RatingLeaderboardEntry>();
        public Action Changed;
        public string Error { get; private set; } = "";
        int generation;
        public RatingLeaderboard(WorldcrossSteam steam,Func<double> time,IEnumerable<ulong> blacklist)
        {
            this.steam=steam; this.time=time; this.blacklist=new HashSet<ulong>(blacklist);
        }
        public void Refresh()
        {
            int request = ++generation;
            global.Clear(); friends.Clear(); Error = ""; Changed?.Invoke();
            if (steam == null || !steam.Initialize() || !steam.Connected) return;
            IntPtr stats = steam.RatingStats;
            ulong find = SteamAPI_ISteamUserStats_FindLeaderboard(stats,Encoding.UTF8.GetBytes("rating\0"));
            steam.ReadResult(find,1104,16,time(),(buffer,failed) => {
                if (request != generation) return;
                if (failed || Marshal.ReadByte(buffer,8) == 0) { Error = "Leaderboard unavailable."; return; }
                ulong board = unchecked((ulong)Marshal.ReadInt64(buffer));
                Download(stats,board,false,1,request);
                Download(stats,board,true,0,request);
            });
        }
        void Download(IntPtr stats,ulong board,bool friendList,int start,int request)
        {
            ulong call = SteamAPI_ISteamUserStats_DownloadLeaderboardEntries(stats,board,friendList ? 3 : 0,
                start,friendList ? 0 : start+99);
            steam.ReadResult(call,1105,24,time(),(buffer,failed) => {
                if (request != generation) return;
                if (failed) { Error = "Leaderboard request failed."; return; }
                ulong entries = unchecked((ulong)Marshal.ReadInt64(buffer,8));
                int count = Marshal.ReadInt32(buffer,16), lastRank = 0;
                var destination = friendList ? friends : global;
                var batch = new List<RatingLeaderboardEntry>();
                for (int i = 0; i < count; i++)
                {
                    var details = new int[2];
                    if (!SteamAPI_ISteamUserStats_GetDownloadedLeaderboardEntry(stats,entries,i,out var row,details,2)) continue;
                    lastRank = row.rank;
                    double timestamp = row.detailCount == 2 ? BitConverter.Int64BitsToDouble(
                        unchecked((long)((ulong)(uint)details[0] | ((ulong)(uint)details[1] << 32)))) : 0;
                    batch.Add(new RatingLeaderboardEntry {
                        user=row.user,name=steam.PersonaName(row.user),score=row.score,timestamp=timestamp
                    });
                }
                Append(destination,batch,friendList ? int.MaxValue : 22500,friendList ? null : blacklist);
                if (!friendList && lastRank > 0 && (global.Count == 0 || global[global.Count-1].rank <= 100))
                    Download(stats,board,false,lastRank+1,request);
                else if (!friendList) global.RemoveAll(entry => entry.rank > 100);
                Changed?.Invoke();
            });
        }
        public static void Append(List<RatingLeaderboardEntry> destination,IEnumerable<RatingLeaderboardEntry> batch,
            int cap,HashSet<ulong> blacklist)
        {
            foreach (var row in batch)
            {
                if (row.score > cap || blacklist != null && blacklist.Contains(row.user)) continue;
                row.rank = destination.Count == 0 ? 1 : row.score == destination[destination.Count-1].score ?
                    destination[destination.Count-1].rank : destination.Count+1;
                destination.Add(row);
            }
            destination.Sort((a,b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) :
                a.timestamp != b.timestamp ? a.timestamp.CompareTo(b.timestamp) : b.user.CompareTo(a.user));
        }
        [StructLayout(LayoutKind.Sequential,Pack=8)]
        struct Entry { public ulong user; public int rank,score,detailCount; public ulong ugc; }
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]
        static extern ulong SteamAPI_ISteamUserStats_FindLeaderboard(IntPtr self,byte[] name);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]
        static extern ulong SteamAPI_ISteamUserStats_DownloadLeaderboardEntries(IntPtr self,ulong board,int type,int start,int end);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamUserStats_GetDownloadedLeaderboardEntry(IntPtr self,ulong entries,int index,
            out Entry entry,[Out] int[] details,int maxDetails);
    }
}
