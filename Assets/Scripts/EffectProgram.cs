using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VividUnity
{
    [Serializable] public sealed class BpmPoint { public double time, beat, bpm; }
    [Serializable] public sealed class ChartMod
    {
        public double beat, duration, from, to;
        public int ease, id, proxy;
    }
    [Serializable] public sealed class FrameMod { public double begin, end; public string function; }
    public sealed class EffectProgram
    {
        public string controller = "obj_base_gimmick";
        public int proxies = 1;
        public ChartMod[] mods;
        public FrameMod[] perFrame;

        static string ReadString(BinaryReader reader)
        {
            var bytes = new List<byte>();
            byte b;
            while ((b = reader.ReadByte()) != 0) bytes.Add(b);
            return Encoding.UTF8.GetString(bytes.ToArray());
        }
        public static EffectProgram Read(BinaryReader reader)
        {
            var program = new EffectProgram();
            var mods = new List<ChartMod>();
            var frames = new List<FrameMod>();
            while (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                int tag = reader.ReadByte();
                if (tag == 0xE1 || tag == 0xFF) break;
                switch (tag)
                {
                    case 0xE2: case 0xE3: break;
                    case 0xE4: program.proxies = reader.ReadByte(); break;
                    case 0xE5: program.controller = ReadString(reader); break;
                    case 0xE9:
                        mods.Add(new ChartMod { beat = reader.ReadSingle(), duration = reader.ReadSingle(),
                            ease = reader.ReadByte(), from = reader.ReadSingle(), to = reader.ReadSingle(),
                            id = reader.ReadByte(), proxy = reader.ReadSByte() });
                        break;
                    case 0xEC:
                        frames.Add(new FrameMod { begin = reader.ReadSingle(), end = reader.ReadSingle(),
                            function = ReadString(reader) });
                        break;
                    default: throw new InvalidDataException("Unknown effect opcode " + tag);
                }
            }
            program.mods = mods.ToArray();
            program.perFrame = frames.ToArray();
            Array.Sort(program.mods, (a, b) => a.beat.CompareTo(b.beat));
            return program;
        }
    }
}
