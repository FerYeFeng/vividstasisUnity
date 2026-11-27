using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class Catalog { public Song[] songs; public string hitSound; }
    [Serializable] public sealed class Song
    {
        public string id, title, artist, bpm, audio, preview, art;
        public float duration;
        public ChartInfo[] charts;
        public Song ForChart(ChartInfo chart) => chart == null ? this : new Song {
            id=id, charts=charts, title=string.IsNullOrEmpty(chart.title) ? title : chart.title,
            artist=string.IsNullOrEmpty(chart.artist) ? artist : chart.artist,
            bpm=string.IsNullOrEmpty(chart.bpm) ? bpm : chart.bpm,
            audio=string.IsNullOrEmpty(chart.audio) ? audio : chart.audio,
            preview=string.IsNullOrEmpty(chart.preview) ? preview : chart.preview,
            art=string.IsNullOrEmpty(chart.art) ? art : chart.art,
            duration=chart.duration>0 ? chart.duration : duration };
    }
    [Serializable] public sealed class ChartInfo
    {
        public string level, designer, difficulty, file;
        public string title, artist, bpm, audio, preview, art;
        public float duration;
        public float constant;
    }

    public sealed class Note
    {
        public int kind, lane, parts, index;
        public double time, end, tick;
        public bool Wide => kind == 1 || kind == 7 || kind == 8;
        public bool Mine => kind == 6 || kind == 7;
        public int InputMask => Wide ? (3 << lane) : (1 << lane);
    }

    public sealed class Chart
    {
        public Note[] notes;
        public int total;
        public double end;
        public bool hasGimmicks;
        public EffectProgram effects;
        public BpmPoint[] bpms;

        public static Chart Load(string path, double initialBpm = 240)
        {
            var list = new List<Note>();
            var tempo = new List<BpmPoint>();
            double bpm = initialBpm > 0 ? initialBpm : 240;
            double previousTime = 0, previousBeat = 0;
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                if (r.ReadByte() != 'V' || r.ReadByte() != 'S' || r.ReadByte() != 'C' ||
                    r.ReadByte() != 1 || r.ReadByte() != 0 || r.ReadByte() != 0xC0)
                    throw new InvalidDataException("Unsupported VSC chart: " + path);
                while (true)
                {
                    int flag = r.ReadByte();
                    if (flag == 0xC1) break;
                    if (flag != 0xA0) throw new InvalidDataException("Missing note header");
                    var note = new Note();
                    double extra = 0;
                    bool hasExtra = false;
                    while ((flag = r.ReadByte()) != 0xA1)
                    {
                        switch (flag)
                        {
                            case 0xA2: note.kind = r.ReadByte(); break;
                            case 0xA3: note.lane = r.ReadByte(); break;
                            case 0xA4: note.time = r.ReadSingle() / 1000.0; break;
                            case 0xA6:
                                while ((flag = r.ReadByte()) != 0xA7)
                                {
                                    int id = r.ReadByte();
                                    double value;
                                    switch (flag)
                                    {
                                        case 0xB0: value = r.ReadByte(); break;
                                        case 0xB1: value = r.ReadSByte(); break;
                                        case 0xB2: value = r.ReadUInt32(); break;
                                        case 0xB3: value = r.ReadInt32(); break;
                                        case 0xB6: value = r.ReadSingle(); break;
                                        default: throw new InvalidDataException("Unsupported chart value " + flag);
                                    }
                                    if (id == 1) { extra = value; hasExtra = true; }
                                }
                                break;
                            default: throw new InvalidDataException("Unsupported note field " + flag);
                        }
                    }
                    if (note.kind == 3)
                    {
                        if (hasExtra && extra > 0)
                        {
                            double beat = previousBeat + (note.time - previousTime) * bpm / 60;
                            tempo.Add(new BpmPoint { time = note.time, beat = beat, bpm = extra });
                            previousTime = note.time; previousBeat = beat;
                            bpm = extra;
                        }
                        continue;
                    }
                    // Kind 4 is an editor sound marker, not a playable note.
                    if (note.kind == 4) continue;
                    if (note.kind != 0 && note.kind != 1 && note.kind != 2 &&
                        note.kind != 6 && note.kind != 7 && note.kind != 8)
                        throw new InvalidDataException("Unsupported note type " + note.kind);
                    if (note.lane < 0 || note.lane > (note.Wide ? 2 : 3) ||
                        double.IsNaN(note.time) || double.IsInfinity(note.time))
                        throw new InvalidDataException("Invalid note lane or time");
                    note.end = note.time;
                    if (note.kind == 2)
                    {
                        if (!hasExtra) throw new InvalidDataException("Hold has no end");
                        // Shipped charts contain zero-length and slightly reversed holds.
                        // They still score a head and tail in the original loader.
                        note.end = Math.Max(note.time, extra / 1000.0);
                        note.tick = 60.0 / bpm;
                        note.parts = (int)Math.Floor(Math.Max(0, note.end - note.time - .150) / note.tick);
                    }
                    list.Add(note);
                }
                int tail = r.ReadByte();
                var effects = tail == 0xE0 ? EffectProgram.Read(r) : null;
                var result = new Chart
                {
                    notes = list.OrderBy(n => n.time).ToArray(),
                    total = list.Sum(n => n.kind == 2 ? 2 + n.parts : 1),
                    end = list.Count == 0 ? 0 : list.Max(n => n.end),
                    hasGimmicks = tail == 0xE0,
                    effects = effects,
                    bpms = tempo.ToArray()
                };
                for (int i = 0; i < result.notes.Length; i++) result.notes[i].index = i;
                return result;
            }
        }
    }
}
