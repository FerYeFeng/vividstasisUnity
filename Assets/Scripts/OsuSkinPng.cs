using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace VividUnity
{
    // Stream oversized true-colour PNGs into a GPU-sized texture without discarding
    // the long gradients used by mania hold bodies. Ordinary images use Unity's decoder.
    public static class OsuSkinPng
    {
        static int Int(byte[] data,int offset) => checked((int)((uint)data[offset]<<24 |
            (uint)data[offset+1]<<16 | (uint)data[offset+2]<<8 | data[offset+3]));
        static void Read(Stream stream,byte[] buffer,int count)
        {
            int offset=0;
            while(offset<count) {
                int read=stream.Read(buffer,offset,count-offset);
                if(read==0) throw new InvalidDataException("Truncated skin PNG.");
                offset+=read;
            }
        }
        static int Paeth(int a,int b,int c)
        {
            int p=a+b-c,pa=Math.Abs(p-a),pb=Math.Abs(p-b),pc=Math.Abs(p-c);
            return pa<=pb&&pa<=pc?a:pb<=pc?b:c;
        }
        public static bool Reduce(byte[] png,int limit,out int width,out int height,out byte[] rgba)
        {
            width=height=0; rgba=null;
            if(png.Length<33 || png[0]!=137 || Encoding.ASCII.GetString(png,1,3)!="PNG") return false;
            int originalWidth=Int(png,16),originalHeight=Int(png,20);
            if(originalWidth<=limit&&originalHeight<=limit) return false;
            if(originalWidth<=0||originalHeight<=0||(long)originalWidth*originalHeight>128L*1024*1024 ||
                png[24]!=8 || (png[25]!=6&&png[25]!=2) || png[26]!=0||png[27]!=0||png[28]!=0)
                throw new InvalidDataException("Unsupported oversized skin PNG.");
            width=Math.Min(originalWidth,Math.Max(1,limit));
            height=Math.Min(originalHeight,Math.Max(1,limit));
            rgba=new byte[checked(width*height*4)];
            using(var compressed=new MemoryStream()) {
                for(int offset=8;offset+12<=png.Length;) {
                    int length=Int(png,offset);
                    if(length<0 || (long)offset+12+length>png.Length)
                        throw new InvalidDataException("Invalid skin PNG chunk.");
                    string type=Encoding.ASCII.GetString(png,offset+4,4);
                    if(type=="IDAT") compressed.Write(png,offset+8,length);
                    offset+=12+length;
                    if(type=="IEND") break;
                }
                if(compressed.Length<6) throw new InvalidDataException("Missing skin PNG image.");
                // PNG IDAT contains a zlib header and checksum around raw deflate.
                compressed.Position=2;
                using(var inflater=new DeflateStream(compressed,CompressionMode.Decompress)) {
                    int channels=png[25]==6?4:3, stride=checked(originalWidth*channels);
                    var row=new byte[stride];
                    var previous=new byte[stride];
                    int destinationY=0;
                    for(int y=0;y<originalHeight;y++) {
                        int filter=inflater.ReadByte();
                        if(filter<0||filter>4) throw new InvalidDataException("Invalid skin PNG filter.");
                        Read(inflater,row,stride);
                        for(int x=0;x<stride;x++) {
                            int a=x>=channels?row[x-channels]:0,b=previous[x],c=x>=channels?previous[x-channels]:0;
                            int predictor=filter==0?0:filter==1?a:filter==2?b:filter==3?(a+b)/2:Paeth(a,b,c);
                            row[x]=unchecked((byte)(row[x]+predictor));
                        }
                        while(destinationY<height && (long)destinationY*(originalHeight-1)/Math.Max(1,height-1)==y) {
                            for(int x=0;x<width;x++) {
                                int source=(int)((long)x*(originalWidth-1)/Math.Max(1,width-1))*channels;
                                int target=((height-1-destinationY)*width+x)*4;
                                rgba[target]=row[source]; rgba[target+1]=row[source+1]; rgba[target+2]=row[source+2];
                                rgba[target+3]=channels==4?row[source+3]:(byte)255;
                            }
                            destinationY++;
                        }
                        var swap=previous; previous=row; row=swap;
                    }
                }
            }
            return true;
        }
    }
}
