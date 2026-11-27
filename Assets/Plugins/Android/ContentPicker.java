package com.vividunity;

import android.app.Activity;
import android.app.Fragment;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import com.unity3d.player.UnityPlayer;
import java.io.*;
import java.util.zip.*;
import org.json.JSONObject;

public final class ContentPicker extends Fragment {
    private String receiver, directory, version;
    private boolean skin;
    public static void choose(final Activity activity, final String receiver,
            final String directory, final String version, final boolean skin) {
        activity.runOnUiThread(() -> {
            ContentPicker fragment=new ContentPicker();
            Bundle args=new Bundle();
            args.putString("receiver",receiver); args.putString("directory",directory);
            args.putString("version",version); args.putBoolean("skin",skin);
            fragment.setArguments(args);
            activity.getFragmentManager().beginTransaction().add(fragment,"VividPicker").commit();
        });
    }
    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
        receiver=getArguments().getString("receiver");
        directory=getArguments().getString("directory");
        version=getArguments().getString("version");
        skin=getArguments().getBoolean("skin");
        Intent intent=new Intent(Intent.ACTION_OPEN_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE); intent.setType("*/*");
        startActivityForResult(intent,71);
    }
    private void send(String method,String value) { UnityPlayer.UnitySendMessage(receiver,method,value); }
    @Override public void onActivityResult(int request,int result,Intent data) {
        if(request!=71) return;
        Activity activity=getActivity();
        activity.getFragmentManager().beginTransaction().remove(this).commit();
        if(result!=Activity.RESULT_OK || data==null) {
            send(skin?"SkinPicked":"ImportFinished","CANCEL"); return;
        }
        Uri uri=data.getData();
        new Thread(() -> {
            try {
                if(skin) {
                    File file=new File(directory,"import.osk");
                    try(InputStream input=activity.getContentResolver().openInputStream(uri);
                            OutputStream output=new FileOutputStream(file)) { transfer(input,output); }
                    send("SkinPicked",file.getAbsolutePath()); return;
                }
                File pending=new File(directory,"Content.pending");
                remove(pending); if(!pending.mkdirs()) throw new IOException("无法创建资源目录");
                try(ZipInputStream zip=new ZipInputStream(new BufferedInputStream(
                        activity.getContentResolver().openInputStream(uri),1024*1024))) {
                    ZipEntry entry=zip.getNextEntry();
                    if(entry==null || !entry.getName().equals(".vivid-content.json"))
                        throw new IOException("请选择配套的 vividstasis-content.zip");
                    ByteArrayOutputStream metadata=new ByteArrayOutputStream();
                    byte[] buffer=new byte[65536]; int n;
                    while((n=zip.read(buffer))!=-1) {
                        if(metadata.size()+n>1024*1024) throw new IOException("资源清单无效");
                        metadata.write(buffer,0,n);
                    }
                    JSONObject manifest=new JSONObject(metadata.toString("UTF-8"));
                    if(!version.equals(manifest.getString("version"))) throw new IOException("资源包版本不匹配");
                    long total=manifest.getLong("bytes"), done=0, stamp=0;
                    int count=0, expected=manifest.getInt("files");
                    if(total<=0 || total>16L*1024*1024*1024 || expected>100000)
                        throw new IOException("资源清单无效");
                    if(pending.getUsableSpace()<total+256L*1024*1024) throw new IOException("存储空间不足");
                    String prefix=pending.getCanonicalPath()+File.separator;
                    while((entry=zip.getNextEntry())!=null) {
                        File target=new File(pending,entry.getName());
                        if(!target.getCanonicalPath().startsWith(prefix)) throw new IOException("资源路径无效");
                        if(entry.isDirectory()) { target.mkdirs(); continue; }
                        target.getParentFile().mkdirs();
                        try(OutputStream output=new BufferedOutputStream(new FileOutputStream(target))) {
                            while((n=zip.read(buffer))!=-1) {
                                done+=n;
                                if(done>total) throw new IOException("资源包大小无效");
                                output.write(buffer,0,n);
                                long now=System.currentTimeMillis();
                                if(now-stamp>250) {
                                    send("ImportProgress","正在导入资源 "+(done*100/total)+"%");
                                    stamp=now;
                                }
                            }
                        }
                        if(++count>expected) throw new IOException("资源包文件数无效");
                    }
                    if(done!=total || count!=expected || !new File(pending,"Library/catalog.json").isFile())
                        throw new IOException("资源包不完整");
                }
                try(OutputStream output=new FileOutputStream(new File(pending,".ready"))) {
                    output.write(version.getBytes("UTF-8"));
                }
                File current=new File(directory,"Content"), old=new File(directory,"Content.previous");
                remove(old);
                if(current.exists() && !current.renameTo(old)) throw new IOException("无法替换旧资源");
                if(!pending.renameTo(current)) {
                    old.renameTo(current); throw new IOException("无法完成资源导入");
                }
                remove(old); send("ImportFinished","OK");
            } catch(Exception error) { send(skin?"SkinPicked":"ImportFinished","导入失败："+error.getMessage()); }
        },"VividContentImport").start();
    }
    private static void transfer(InputStream input,OutputStream output) throws IOException {
        byte[] buffer=new byte[65536]; int n;
        while((n=input.read(buffer))!=-1) output.write(buffer,0,n);
    }
    private static void remove(File file) throws IOException {
        if(!file.exists()) return;
        if(file.isDirectory()) {
            File[] children=file.listFiles();
            if(children==null) throw new IOException("无法读取资源目录");
            for(File child:children) remove(child);
        }
        if(!file.delete()) throw new IOException("无法清理资源目录");
    }
}
