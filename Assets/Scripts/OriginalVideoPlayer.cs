using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace VividUnity
{
    public sealed class OriginalVideoPlayer : MonoBehaviour
    {
        const string FrameName="video:frame";
        VideoPlayer player;
        GmlRuntime runtime;
        int status;
        bool loop;
        float volume=1;
        public bool UsedByRuntime {get;private set;}
        public void Bind(GmlRuntime target)
        {
            if(runtime==target) return;
            Close(); runtime=target; UsedByRuntime=false;
            if(player==null) {
                player=gameObject.AddComponent<VideoPlayer>();
                player.playOnAwake=false;
                player.renderMode=VideoRenderMode.APIOnly;
                player.audioOutputMode=VideoAudioOutputMode.Direct;
                player.prepareCompleted+=Prepared;
                player.loopPointReached+=Finished;
                player.errorReceived+=(source,message)=> {
                    status=0;
                    Debug.LogError("Original video failed: "+source.url+"\n"+message);
                };
            }
            target.DynamicTexture=name=>name==FrameName?player.texture:null;
            target.BindHostValue("working_directory",ContentFiles.Root + Path.DirectorySeparatorChar);
            target.BindNative("video_open",args=> {
                UsedByRuntime=true;
                Close();
                string name=GmlRuntime.String(args[0]).Replace('\\','/');
                int marker=name.LastIndexOf("/MOVIE/",StringComparison.OrdinalIgnoreCase);
                string file=marker>=0?name.Substring(marker+7):Path.GetFileName(name);
                if(Path.GetFileName(file)!=file) throw new InvalidDataException("Invalid video filename: "+name);
                string path=Path.Combine(ContentFiles.Root,"MOVIE",file);
                if(!File.Exists(path)) throw new FileNotFoundException("Missing original video",path);
                player.url=path; player.isLooping=loop; status=1;
                player.Prepare(); return 0d;
            });
            target.BindNative("video_close",args=> {Close();return null;});
            target.BindNative("video_get_status",args=>(double)status);
            target.BindNative("video_enable_loop",args=> {loop=GmlRuntime.Truth(args[0]);player.isLooping=loop;return null;});
            target.BindNative("video_set_volume",args=> {
                volume=Mathf.Clamp01((float)GmlRuntime.Number(args[0]));
                if(player.isPrepared) SetVolume();
                return null;
            });
            target.BindNative("video_get_volume",args=>(double)volume);
            target.BindNative("video_pause",args=> {if(status==2) {player.Pause();status=3;} return null;});
            target.BindNative("video_resume",args=> {if(status==3) {player.Play();status=2;} return null;});
            target.BindNative("video_get_position",args=>Math.Max(0,player.time*1000));
            target.BindNative("video_get_duration",args=>player.length*1000);
            target.BindNative("video_seek_to",args=> {if(player.canSetTime) player.time=GmlRuntime.Number(args[0])/1000;return null;});
            target.BindNative("video_draw",args=>new List<object> {player.texture!=null?0d:-1d,FrameName,-1d});
        }
        void SetVolume()
        {
            for(ushort track=0;track<player.audioTrackCount;track++) player.SetDirectAudioVolume(track,volume);
        }
        void Prepared(VideoPlayer source)
        {
            if(status!=1) return;
            SetVolume(); status=2; source.Play();
            runtime?.DispatchAsync("video_start");
        }
        void Finished(VideoPlayer source)
        {
            if(loop) return;
            status=0;
            runtime?.DispatchAsync("video_end");
        }
        public void Close()
        {
            status=0;
            if(player!=null) player.Stop();
        }
        void OnDisable() => Close();
        void OnDestroy() => Close();
    }
}
