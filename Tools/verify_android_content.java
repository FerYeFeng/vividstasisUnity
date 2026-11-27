import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.zip.*;

public final class verify_android_content {
    public static void main(String[] args) throws Exception {
        long bytes=0;
        int count=0;
        String manifest;
        try(ZipInputStream zip=new ZipInputStream(new BufferedInputStream(new FileInputStream(args[0]),1048576))) {
            ZipEntry first=zip.getNextEntry();
            if(first==null || !first.getName().equals(".vivid-content.json"))
                throw new IOException("Missing leading content manifest");
            manifest=new String(zip.readAllBytes(),StandardCharsets.UTF_8);
            ZipEntry entry;
            byte[] buffer=new byte[65536];
            while((entry=zip.getNextEntry())!=null) {
                if(entry.getName().startsWith("/") || entry.getName().contains(".."))
                    throw new IOException("Unsafe content path");
                int read;
                while((read=zip.read(buffer))!=-1) bytes+=read;
                if(!entry.isDirectory()) count++;
            }
        }
        if(!manifest.contains("\"files\":"+count) || !manifest.contains("\"bytes\":"+bytes))
            throw new IOException("Content manifest did not match the complete ZIP stream");
        System.out.println("PASS: Java ZipInputStream read and CRC validation, "+count+" files, "+bytes+" bytes.");
    }
}
