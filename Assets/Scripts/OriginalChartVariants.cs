using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class OriginalContent
    {
        public string[] charts;
        public OriginalContentAudio[] audio;
    }
    [Serializable] public sealed class OriginalContentAudio
    {
        public string name, file;
        public float duration;
    }
    public static class OriginalChartVariants
    {
        public static int IndicatorFrame(string difficulty, bool backstage=false)
        {
            switch(difficulty) {
                case "OPENING": case "OPENING_STORY": return 0;
                case "MIDDLE": case "MIDDLE_STORY": return 1;
                case "FINALE": case "FINALE_STORY": return 2;
                case "ENCORE": return backstage?5:3;
                case "ENCORE_STORY": return 3;
                default: return 4;
            }
        }
        public static Song NarrativeSong(Song normal, object liveSong, bool shatter)
        {
            if(normal!=null && !shatter) return normal;
            string id=GmlRuntime.String(GmlRuntime.Member(liveSong,"chart_id"));
            if(string.IsNullOrEmpty(id)) throw new InvalidDataException("Original narrative song has no chart ID.");
            string jacket=GmlRuntime.String(GmlRuntime.Member(liveSong,"jacket"));
            return new Song {
                id=id,title=GmlRuntime.String(GmlRuntime.Member(liveSong,"name")),
                artist=GmlRuntime.String(GmlRuntime.Member(liveSong,"artist")),
                bpm=GmlRuntime.String(GmlRuntime.Member(liveSong,"bpm_display")),
                art=string.IsNullOrEmpty(jacket)?normal?.art ?? "Art/generic.png":
                    "../Story/Art/"+jacket+"_0.png",
                audio=normal?.audio,preview=normal?.preview,duration=normal?.duration ?? 0,
                charts=normal?.charts ?? Array.Empty<ChartInfo>()
            };
        }
        public static ChartInfo Resolve(Song song,ChartInfo normal,object liveSong,int index,object options,
            OriginalContent content)
        {
            string chartId=GmlRuntime.String(GmlRuntime.Member(liveSong,"chart_id"));
            if(string.IsNullOrEmpty(chartId)) chartId=song.id;
            string difficulty=GmlRuntime.String(GmlRuntime.Member(options,"force_chart"));
            if(string.IsNullOrEmpty(difficulty)) difficulty=index==4?"PRELUDE":
                normal?.difficulty ?? new[]{"OPENING","MIDDLE","FINALE","ENCORE"}[Math.Max(0,Math.Min(3,index))];
            string file="Charts/"+chartId+"/"+difficulty+".vsb";
            if(!content.charts.Contains(file))
                throw new FileNotFoundException("Original narrative chart is not imported: "+file,file);
            var encore=index==3?GmlRuntime.Member(liveSong,"enc_data"):null;
            var audioName=GmlRuntime.String(GmlRuntime.Member(encore,"audio_id") ??
                GmlRuntime.Member(liveSong,"audio_id"));
            var audio=content.audio.FirstOrDefault(item=>item.name==audioName) ??
                content.audio.FirstOrDefault(item=>item.name=="music_chart_"+chartId);
            bool mappedAudio=audioName.StartsWith("unity_audio_",StringComparison.Ordinal);
            bool useNormalAudio=(string.IsNullOrEmpty(audioName) || mappedAudio) && normal!=null;
            if(!useNormalAudio && audio==null)
                throw new FileNotFoundException("Original narrative audio is not imported: "+audioName);
            bool shatter=GmlRuntime.Truth(GmlRuntime.Member(options,"boundary_shatter"));
            return new ChartInfo {
                file=file,difficulty=difficulty,level=shatter?
                    GmlRuntime.String(GmlRuntime.Member(liveSong,"difficulty_number")):normal?.level ?? "?",
                designer=shatter?GmlRuntime.String(GmlRuntime.Member(liveSong,"note_designer")):
                    normal?.designer ?? "",constant=normal?.constant ?? 0,
                title=shatter?GmlRuntime.String(GmlRuntime.Member(liveSong,"name")):normal?.title,
                artist=shatter?GmlRuntime.String(GmlRuntime.Member(liveSong,"artist")):normal?.artist,bpm=normal?.bpm,
                audio=useNormalAudio?normal.audio:audio?.file ?? normal?.audio,
                duration=useNormalAudio?normal.duration:audio?.duration ?? normal?.duration ?? 0,
                art=normal?.art,preview=normal?.preview
            };
        }
    }
}
