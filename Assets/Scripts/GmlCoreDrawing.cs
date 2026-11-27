using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    public sealed partial class GmlRuntime
    {
        public GmlObject noteRenderer, heldRenderer;
        List<object>[] originalLanes;
        int[][] noteIndices;
        readonly int[] nextVisualNote = new int[7];
        int playRevision = -1;
        bool? whiteNoteSkin;
        Dictionary<string, object>[] heldVisuals;
        readonly GmlObject[] laneBeams = new GmlObject[4];
        internal void VisitChartData(Action<object> visit)
        {
            if(originalLanes!=null) {
                visit(originalLanes);
                foreach(var lane in originalLanes) {
                    visit(lane);
                    foreach(var note in lane) visit(note);
                }
            }
            if(noteIndices!=null) {
                visit(noteIndices);
                foreach(var lane in noteIndices) visit(lane);
            }
        }
        public bool LanePressed(int lane) => lane>=0 && lane<laneBeams.Length &&
            laneBeams[lane]!=null && Truth(Member(laneBeams[lane],"pressed"));
        public float LaneCenter(int lane)
        {
            var lanes=Member(cc,"lanes") as List<object>;
            return lanes!=null && lane>=0 && lane<4 && lane<lanes.Count ?
                (float)Number(Member(lanes[lane],"position")) : 126+lane*23;
        }
        public float LaneWidth(Note note)
        {
            var lanes=Member(cc,"lanes") as List<object>;
            if(lanes==null || lanes.Count<4) return note.Wide?45:22;
            double Position(int lane) => Number(Member(lanes[lane],"position"));
            double CellWidth(int lane) => lane==0 ? Math.Abs(Position(1)-Position(0)) :
                lane==3 ? Math.Abs(Position(3)-Position(2)) :
                (Math.Abs(Position(lane)-Position(lane-1))+Math.Abs(Position(lane+1)-Position(lane)))/2;
            int index=Math.Max(0,Math.Min(note.Wide?2:3,note.lane));
            double width=note.Wide ? Math.Abs(Position(index+1)-Position(index))+
                (CellWidth(index)+CellWidth(index+1))/2 : CellWidth(index);
            return double.IsNaN(width)||double.IsInfinity(width) ? note.Wide?45:22 :
                (float)Math.Max(0,width-1);
        }
        void SetupCoreDrawing(Chart chart)
        {
            Array.Clear(nextVisualNote, 0, nextVisualNote.Length);
            heldVisuals = new Dictionary<string, object>[chart.notes.Length];
            for (int i = 0; i < chart.notes.Length; i++)
                if (chart.notes[i].kind == 2)
                    heldVisuals[i] = new Dictionary<string, object> { { "j", 0d }, { "held", false } };
            originalLanes = new List<object>[7]; noteIndices = new int[7][];
            var lanes = new List<object>();
            for (int i = 0; i < 7; i++)
            {
                noteIndices[i] = chart.notes.Where(n => (n.Wide ? n.lane + 4 : n.lane) == i)
                    .Select(n => n.index).ToArray();
                originalLanes[i] = noteIndices[i].Select(index =>
                {
                    var n = chart.notes[index];
                    int type = n.kind == 2 ? 3 : n.kind == 1 ? 4 : n.kind == 6 ? 5 : n.kind == 7 ? 6 : n.kind == 8 ? 7 : 0;
                    return (object)new Dictionary<string, object> { { "type", (double)type }, { "ms", n.time * 1000 },
                        { "holdEnd", n.end * 1000 } };
                }).ToList();
                lanes.Add(new Dictionary<string, object> { { "position", i < 4 ? 126d + i * 23 : 137d + (i - 4) * 23 },
                    { "notes", originalLanes[i] }, { "nextNote", 0d } });
            }
            cc["lanes"] = lanes;
            noteRenderer = Create("obj_note_rendering", 0, 0, 150);
            // Draw sustained holds before the note renderer so LR remains visible.
            heldRenderer = Create("obj_pressed_holds", 0, 0, 151);
            foreach (var overlay in instances.Where(instance => instance.type == "o_noteoverlay" ||
                instance.type.StartsWith("o_holdnote_overlay", StringComparison.Ordinal)))
                overlay["depth"] = 152d;
            heldRenderer["lanes"] = Enumerable.Range(0, 4).Select(_ => (object)new List<object>()).ToList();
            for (int lane = 0; lane < laneBeams.Length; lane++)
                laneBeams[lane] = Create("o_pressindicator", 126 + lane * 23, 144, -360,
                    new Dictionary<string, object> { { "image_index", lane < 2 ? 0d : 1d }, { "image_speed", 0d } });
            foreach (string name in new[] { "o_combodisplay", "o_judgement_ingame", "o_earlylate_display", "obj_judgement_display" })
            {
                if(instances.Any(o=>o.type==name)) continue;
                Create(name,name=="o_judgement_ingame" ? 160 : 152,
                    name=="o_combodisplay" ? 4 : name=="o_judgement_ingame" ? 24 : 151, -380);
            }
        }
        public void SyncInput(int heldMask, bool mirror)
        {
            for (int lane = 0; lane < laneBeams.Length; lane++)
            {
                var beam = laneBeams[lane];
                if (beam == null) continue;
                int inputLane = mirror ? 3 - lane : lane;
                beam["y"] = TargetY;
                Invoke(Member(beam, "set"), beam, (heldMask & (1 << inputLane)) != 0);
            }
        }
        public void NotifyJudgement(PlaySession session,Note note,Judge judge,double timing)
        {
            var gauge = instances.FirstOrDefault(instance => !instance.destroyed && instance.type == "o_challengegauge");
            if (gauge != null) Invoke(Member(gauge,"process_judgement"),gauge,(double)(int)judge,note.kind == 2);
            global["currentcombo"]=(double)session.combo; global["currentscore"]=(double)session.Score;
            global["gamescore"]=(double)session.ExScore;
            global["minusscore"] = 1010000d - ((session.counts[1] * .01 + session.counts[2] * .26 +
                session.counts[3] * .51 + session.counts[4] * 1.01) * 1000000 / Math.Max(1, session.chart.total));
            global["accuracy"]=new Dictionary<string,object>{{"value",session.Accuracy}};
            global["x_accuracy"]=new Dictionary<string,object>{{"value",session.XAccuracy}};
            foreach(string type in new[]{"obj_judgement_display","o_judgement_ingame"})
            {
                var obj=instances.Find(o=>o.type==type);
                if(obj!=null) Invoke(Member(obj,"hit"),obj,(double)(int)judge);
            }
            if(judge<Judge.Failed) RunEvent(instances.Find(o=>o.type=="o_combodisplay"),"Other_10");
            if((note.kind==0 || note.kind==8) && Math.Abs(timing)>.035)
            {
                var obj=instances.Find(o=>o.type=="o_earlylate_display");
                if(obj!=null) Invoke(Member(obj,"hit"),obj,Math.Floor(Math.Abs(timing)*1000),timing<0);
            }
        }
        public void SyncPlay(PlaySession session, bool mirror)
        {
            if (playRevision != session.Revision) {
                Array.Clear(nextVisualNote, 0, nextVisualNote.Length);
                playRevision = session.Revision;
            }
            global["count_miss"] = (double)session.counts[4];
            global["count_good"] = (double)session.counts[3];
            global["count_great"] = (double)session.counts[2];
            foreach (var beam in laneBeams) if (beam != null) beam["y"] = TargetY;
            if (instances.Any(o => o.type == "obj_extendnova_gimmick" || o.type == "obj_sekaisen_gimmick"))
            {
                bool white=Mod("en_whiteoverlay")!=0;
                if (whiteNoteSkin != white) {
                    whiteNoteSkin = white;
                    var skins=(List<object>)noteRenderer["lane_sprites"];
                    for(int i=0;i<7;i++)
                        skins[i]=i<4 ?
                            new List<object> { white?"sp_note_chip_extendnova":"sp_note_chip_normal",
                                white?"sp_note_chip_extendnova":"sp_note_chip_normal",
                                white?"sp_note_hold_extendnova":"sp_note_hold_normal",
                                white?"sp_note_chip_extendnova":"sp_note_chip_normal","sp_note_chip_mine_normal" } :
                            new List<object> { white?"sp_note_bumper_extendnova":"sp_note_bumper_normal",
                                "sp_note_bumper_timing_normal","sp_note_bumper_mine_normal" };
                }
            }
            var lanes = (List<object>)cc["lanes"];
            var held = (List<object>)heldRenderer["lanes"];
            for (int lane = 0; lane < 7; lane++)
            {
                var row = (Dictionary<string, object>)lanes[lane];
                int first = nextVisualNote[lane];
                while (first < noteIndices[lane].Length && session.states[noteIndices[lane][first]] != 0) first++;
                nextVisualNote[lane] = first;
                row["nextNote"] = (double)first;
                int visual = mirror ? lane < 4 ? 3 - lane : 6 - lane : lane < 4 ? lane : lane - 4;
                row["position"] = lane < 4 ? 126d + visual * 23 : 137d + visual * 23;
                if (lane >= 4) continue;
                var list = (List<object>)held[lane]; list.Clear();
            }
            foreach (int index in session.ActiveHolds)
            {
                if (session.states[index] != 1) continue;
                int lane = session.chart.notes[index].lane;
                var visual = heldVisuals[index];
                visual["j"] = (double)Array.BinarySearch(noteIndices[lane], index);
                visual["held"] = session.HoldHeld(index);
                ((List<object>)held[lane]).Add(visual);
            }
        }
        void DrawGameplayIndicators()
        {
            drawingOwner = "cc";
            drawingDepth = -400;
            drawShader = null; drawMatrix = UnityEngine.Matrix4x4.identity; surfaceTarget = null;
            uniforms.Clear(); samplers.Clear();
            blendSource = 5; blendDestination = 10; blendOperation = 0; colorMask = 15;
            float alpha=UnityEngine.Mathf.Clamp01((float)Mod("uialpha",1));
            if(alpha<=0) return;
            var tint=new UnityEngine.Color(1,1,1,alpha);
            bool fullCombo = Truth(Member(global, "op_fcacindicator")) && Number(Member(global, "count_miss")) == 0;
            if (fullCombo) {
                Sprite("sp_fc_indicator", 0, 209, 2, 1, 1, 0, tint);
                if (Number(Member(global, "count_good")) == 0 && Number(Member(global, "count_great")) == 0)
                    Sprite("sp_fc_indicator", 1, 218, 2, 1, 1, 0, tint);
            }
            if (Truth(Member(global, "op_autoplay")))
                Sprite("sp_fc_indicator", 2, fullCombo ? 227 : 209, 2, 1, 1, 0, tint);
        }
    }
}
