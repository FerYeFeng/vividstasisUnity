using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VividUnity;

public static class VerifyWorldcross
{
    static int assertions;
    static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new Exception(message);
    }
    public static void Main()
    {
        try { Run(); Console.WriteLine("PASS: " + assertions + " Worldcross protocol/state assertions; no Steam initialization or game launch."); }
        catch (Exception e) { Console.WriteLine("FAIL: " + e); Environment.ExitCode = 1; }
    }
    static void Run()
    {
        var host = new WorldcrossState { localId = 1, ownerId = 1, lobbyId = 42 };
        var guest = new WorldcrossState { localId = 2, ownerId = 1, lobbyId = 42 };
        var traffic = new Queue<Tuple<ulong, byte[]>>();
        double time = 0;
        foreach (var state in new[] { host, guest }) {
            state.members.Add(new WorldcrossMember { id = 1, name = "Host" });
            state.members.Add(new WorldcrossMember { id = 2, name = "Guest" });
        }
        host.Send = bytes => traffic.Enqueue(Tuple.Create(1UL, bytes));
        guest.Send = bytes => traffic.Enqueue(Tuple.Create(2UL, bytes));
        Action flush = () => {
            int safety = 0;
            while (traffic.Count > 0) {
                Check(++safety < 100, "packet echo loop terminates");
                var item = traffic.Dequeue();
                Check(host.Receive(item.Item2, item.Item1, time), "host reads source-format packet " + item.Item2[0]);
                Check(guest.Receive(item.Item2, item.Item1, time), "guest reads source-format packet " + item.Item2[0]);
            }
        };
        var song = new WorldcrossSong(300, 3);
        byte[] expected = { 4, 44, 1, 3 };
        Check(WorldcrossState.Packet(4, w => { w.Write((ushort)300); w.Write((sbyte)3); }).SequenceEqual(expected), "aligned little endian song packet matches GML");
        Check(WorldcrossState.Packet(60, w => { w.Write((ushort)12345); w.Write((byte)13); }).SequenceEqual(new byte[] {60,57,48,13}), "player info wire format");
        Check(WorldcrossState.InviteCode(33) == "AB", "original reverse-base-33 invitation alphabet");
        Check(WorldcrossState.InviteCode(109775244234567890).Length == 6, "invite code truncated to six");
        Check(WorldcrossState.NormalizeCode("a!b-c1234") == "ABC123", "uppercase clipboard input truncated");
        Check(!host.Receive(expected, 2, time) && host.queue.Count == 0, "guest cannot select song");
        Check(!host.Receive(new byte[] {11}, 1, time), "start without queued song ignored");
        for (int length = 0; length < expected.Length; length++)
            Check(!host.Receive(expected.Take(length).ToArray(), 1, time) && host.queue.Count == 0, "truncated song rejected without mutation");
        host.ShadowSong(song); flush();
        Check(guest.shadow.Value.id == 300, "host song hover reaches guest");
        host.SelectSong(song); flush();
        Check(host.Local.ready == 1 && guest.Local.ready == 0 && !host.shadow.HasValue, "selection resets readiness and clears shadow");
        host.StartCountdown();
        Check(traffic.Count == 0, "host cannot start before guests are ready");
        guest.SetReady(true); flush();
        Check(host.AllReady, "all members ready");
        int hostStarts = 0, guestStarts = 0;
        host.StartSong = s => { hostStarts++; Check(s.id == 300 && s.difficulty == 3, "host starts selected chart"); };
        guest.StartSong = s => guestStarts++;
        host.StartCountdown(); flush();
        Check(guest.countdown == 3, "countdown broadcast");
        guest.SetReady(false); flush();
        Check(host.countdown == -1 && guest.countdown == -1, "unready cancels countdown on both peers");
        time = 5; host.Tick(time); flush();
        Check(hostStarts == 0, "canceled countdown never starts");
        guest.SetReady(true); flush(); host.StartCountdown(); flush();
        for (int i = 0; i < 3; i++) { time += 1; host.Tick(time); flush(); }
        Check(hostStarts == 1 && guestStarts == 1 && host.queue.Count == 0 && guest.playing, "exactly one start, queue consumed");
        Check(host.members.All(m => m.ready == 2 && !m.reported), "playing players need final reports");
        host.Score(990000, 2, false); flush();
        Check(guest.Member(1).score == 990000 && !host.Member(1).reported, "live score does not finish player");
        guest.Score(1000000, 3, true); flush();
        host.Tick(time); flush();
        Check(host.playing, "one finished player still waits");
        int results = 0; host.ShowResults = () => results++; guest.ShowResults = () => results++;
        host.Score(999999, 2, true); flush(); host.Tick(time); flush();
        Check(results == 2 && host.winner == "Guest" && guest.winner == "Guest", "all reports trigger results and highest score wins");
        Check(host.members.All(m => m.ready == 0), "results reset ready states");
        host.SendQueue(); flush();
        Check(guest.previous.Value.id == 300 && guest.winner == "Guest", "rejoining queue packet includes previous song and NUL terminated winner");
        guest.PlayerInfo(12345, 13); flush();
        Check(host.Member(2).rating == 12345 && host.Member(2).playerClass == 13, "profile sync");
        guest.Sticker(11); flush();
        Check(host.Member(2).sticker == 11, "last of twelve stickers");
        Check(!host.Receive(new byte[] {61,12}, 2, time), "out of bounds sticker ignored");
        Check(!host.Receive(WorldcrossState.Packet(22,w => {w.Write(float.NaN);w.Write((byte)1);}),2,time), "nonfinite score rejected");
        var queueBefore = host.queue.Count;
        Check(!host.Receive(new byte[] {6,1,44,1,3,1,1},1,time) && host.queue.Count == queueBefore, "truncated queue rejected atomically");
        host.Reset();
        Check(host.lobbyId == 0 && host.members.Count == 0 && !host.previous.HasValue && !host.waiting, "leave clears room state");
    }
}
