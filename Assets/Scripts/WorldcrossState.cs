using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace VividUnity
{
    public struct WorldcrossSong
    {
        public ushort id;
        public sbyte difficulty;
        public WorldcrossSong(int id, int difficulty) { this.id = checked((ushort)id); this.difficulty = checked((sbyte)difficulty); }
    }

    public sealed class WorldcrossMember
    {
        public ulong id;
        public string name = "";
        public byte ready, flag = 1, playerClass;
        public ushort rating;
        public float score;
        public bool reported = true;
        public int sticker = -1;
        public double stickerAt;
    }

    // GameMaker buffers use alignment 1, little endian integers and NUL-terminated UTF-8.
    public sealed class WorldcrossState
    {
        public readonly List<WorldcrossMember> members = new List<WorldcrossMember>();
        public readonly List<WorldcrossSong> queue = new List<WorldcrossSong>();
        public ulong localId, ownerId, lobbyId;
        public string code = "", winner = "";
        public WorldcrossSong? previous, shadow;
        public int countdown = -1;
        public bool playing, waiting;
        public double countdownAt;
        public bool IsHost => lobbyId != 0 && localId == ownerId;
        public WorldcrossMember Local => Member(localId);
        public bool AllReady => queue.Count > 0 && members.Count > 0 && members.All(m => m.ready == 1);
        public Action<byte[]> Send;
        public Action<WorldcrossSong> StartSong;
        public Action ShowResults, Changed;
        public Action<int> CountdownSound;
        public WorldcrossMember Member(ulong id) => members.Find(m => m.id == id);

        public void Reset()
        {
            lobbyId = ownerId = 0;
            code = winner = "";
            queue.Clear(); members.Clear();
            previous = shadow = null;
            countdown = -1; playing = waiting = false;
            Changed?.Invoke();
        }
        public static string InviteCode(ulong id)
        {
            const string chars = "ABCDEFHJKLMNPQRSTUVWXYZ0123456789";
            var result = new StringBuilder();
            while (id != 0 && result.Length < 6) { result.Append(chars[(int)(id % (ulong)chars.Length)]); id /= (ulong)chars.Length; }
            return result.ToString();
        }
        public static string NormalizeCode(string value)
        {
            return new string((value ?? "").ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9').Take(6).ToArray());
        }
        static void Song(BinaryWriter w, WorldcrossSong value) { w.Write(value.id); w.Write(value.difficulty); }
        static WorldcrossSong Song(BinaryReader r)
        {
            var result = new WorldcrossSong(r.ReadUInt16(), r.ReadSByte());
            if (result.difficulty < -1 || result.difficulty > 3) throw new InvalidDataException("Invalid difficulty.");
            return result;
        }
        static void String(BinaryWriter w, string value) { w.Write(Encoding.UTF8.GetBytes(value ?? "")); w.Write((byte)0); }
        static string String(BinaryReader r)
        {
            var bytes = new List<byte>();
            for (int i = 0; i < 4096; i++) { byte b = r.ReadByte(); if (b == 0) return Encoding.UTF8.GetString(bytes.ToArray()); bytes.Add(b); }
            throw new InvalidDataException("Unterminated string.");
        }
        public static byte[] Packet(byte type, Action<BinaryWriter> body = null)
        {
            using (var stream = new MemoryStream())
            {
                using (var w = new BinaryWriter(stream, Encoding.UTF8, true)) { w.Write(type); body?.Invoke(w); }
                return stream.ToArray();
            }
        }
        public void SelectSong(WorldcrossSong song) { if (IsHost) Send?.Invoke(Packet(4, w => Song(w, song))); }
        public void ShadowSong(WorldcrossSong song) { if (IsHost) Send?.Invoke(Packet(40, w => Song(w, song))); }
        public void SetReady(bool ready) { if (lobbyId != 0 && (!ready || queue.Count > 0)) Send?.Invoke(Packet(12, w => w.Write((byte)(ready ? 1 : 0)))); }
        public void PlayerInfo(ushort rating, byte playerClass) => Send?.Invoke(Packet(60, w => { w.Write(rating); w.Write(playerClass); }));
        public void Sticker(int sticker) { if (sticker >= 0 && sticker < 12) Send?.Invoke(Packet(61, w => w.Write((byte)sticker))); }
        public void Score(float score, byte flag, bool final)
        {
            if (!playing || float.IsNaN(score) || float.IsInfinity(score)) return;
            Send?.Invoke(Packet((byte)(final ? 20 : 22), w => { w.Write(score); w.Write(flag); }));
            if (final) waiting = true;
        }
        public void StartCountdown()
        {
            if (IsHost && AllReady && countdown < 0 && !playing) Send?.Invoke(Packet(10, w => w.Write((sbyte)3)));
        }
        public void CancelCountdown()
        {
            if (IsHost && countdown >= 0) Send?.Invoke(Packet(10, w => w.Write((sbyte)-1)));
            countdown = -1;
        }
        public void SendQueue()
        {
            if (!IsHost) return;
            Send?.Invoke(Packet(6, w => {
                w.Write((byte)queue.Count);
                foreach (var song in queue) Song(w, song);
                w.Write((byte)members.Count);
                foreach (var member in members) { w.Write(member.id); w.Write(member.ready); }
                w.Write(previous.HasValue);
                if (previous.HasValue) { Song(w, previous.Value); String(w, winner); }
            }));
        }
        public void Tick(double time)
        {
            if (!IsHost) return;
            if (countdown >= 0 && time >= countdownAt)
            {
                // Wait for our own Steam chat echo before sending the next step.
                countdownAt = double.PositiveInfinity;
                if (!AllReady) CancelCountdown();
                else Send?.Invoke(countdown <= 1 ? Packet(11) : Packet(10, w => w.Write((sbyte)(countdown - 1))));
            }
            if (playing && members.Count > 0 && members.All(m => m.reported))
            {
                playing = false;
                Send?.Invoke(Packet(30));
            }
        }

        public bool Receive(byte[] bytes, ulong sender, double time)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > 4096 || Member(sender) == null) return false;
            byte type = bytes[0];
            bool hostOnly = type == 4 || type == 6 || type == 10 || type == 11 || type == 30 || type == 40;
            if (hostOnly && sender != ownerId) return false;
            var member = Member(sender);
            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes, 1, bytes.Length - 1), Encoding.UTF8))
                {
                    switch (type)
                    {
                        case 4:
                            var picked = Song(r);
                            if (playing) return false;
                            CancelCountdown();
                            shadow = null; queue.Clear(); queue.Add(picked);
                            foreach (var m in members) m.ready = (byte)(m.id == ownerId ? 1 : 0);
                            break;
                        case 6:
                            int count = r.ReadByte();
                            if (count > 32) return false;
                            var songs = new List<WorldcrossSong>();
                            for (int i = 0; i < count; i++) songs.Add(Song(r));
                            int memberCount = r.ReadByte();
                            if (memberCount > 8) return false;
                            var statuses = new List<KeyValuePair<ulong, byte>>();
                            for (int i = 0; i < memberCount; i++) statuses.Add(new KeyValuePair<ulong, byte>(r.ReadUInt64(), r.ReadByte()));
                            bool hasPrevious = r.ReadBoolean();
                            WorldcrossSong? last = hasPrevious ? Song(r) : (WorldcrossSong?)null;
                            string lastWinner = hasPrevious ? String(r) : "";
                            queue.Clear(); queue.AddRange(songs);
                            foreach (var status in statuses) { var m = Member(status.Key); if (m != null) m.ready = status.Value; }
                            members.Sort((a, b) => statuses.FindIndex(s => s.Key == a.id).CompareTo(statuses.FindIndex(s => s.Key == b.id)));
                            previous = last; winner = lastWinner;
                            break;
                        case 10:
                            int value = r.ReadSByte();
                            if (value < -1 || value > 3 || playing || value >= 0 && queue.Count == 0) return false;
                            countdown = value; countdownAt = time + 1;
                            if (value > 0) CountdownSound?.Invoke(value);
                            break;
                        case 11:
                            if (queue.Count == 0 || playing) return false;
                            var game = queue[0]; queue.RemoveAt(0);
                            previous = game; winner = ""; shadow = null; countdown = -1; playing = true; waiting = false;
                            foreach (var m in members) { m.reported = false; m.score = 0; m.flag = 1; m.ready = 2; }
                            StartSong?.Invoke(game);
                            break;
                        case 12:
                            byte ready = r.ReadByte();
                            if (ready > 1 || playing) return false;
                            member.ready = ready;
                            CancelCountdown();
                            break;
                        case 20:
                        case 22:
                            float score = r.ReadSingle(); byte flag = r.ReadByte();
                            if (float.IsNaN(score) || float.IsInfinity(score) || score < 0 || score > 1010000 || flag < 1 || flag > 5) return false;
                            member.score = score; member.flag = flag;
                            if (type == 20) member.reported = true;
                            break;
                        case 30:
                            foreach (var m in members) m.ready = 0;
                            winner = members.OrderByDescending(m => m.score).FirstOrDefault()?.name ?? "";
                            playing = false;
                            if (waiting) { waiting = false; ShowResults?.Invoke(); }
                            break;
                        case 40: shadow = Song(r); break;
                        case 60:
                            ushort rating = r.ReadUInt16(); byte playerClass = r.ReadByte();
                            member.rating = rating; member.playerClass = playerClass;
                            break;
                        case 61:
                            int sticker = r.ReadByte();
                            if (sticker >= 12) return false;
                            member.sticker = sticker; member.stickerAt = time;
                            break;
                        default: return false;
                    }
                }
            }
            catch (EndOfStreamException) { return false; }
            catch (InvalidDataException) { return false; }
            Changed?.Invoke();
            return true;
        }
    }
}
