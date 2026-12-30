package com.tritime.app;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.time.Instant;
import java.time.LocalDateTime;
import java.time.ZoneId;
import java.time.ZoneOffset;
import java.time.zone.ZoneOffsetTransition;
import java.time.zone.ZoneRules;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.zip.GZIPInputStream;

/** A bounded IANA fallback for phones whose installed rules predate the bundled release. */
final class CivilRules {
    private static volatile Map<String,CivilRules> data=Collections.emptyMap();
    private String encoded;
    private volatile ZoneRules rules;

    private CivilRules(String encoded){this.encoded=encoded;}
    static void install(InputStream compressed,String installedVersion)throws IOException{
        try(BufferedReader reader=new BufferedReader(new InputStreamReader(
                new GZIPInputStream(compressed),StandardCharsets.US_ASCII))){
            String[] header=reader.readLine().split("\t");
            if(installedVersion!=null && installedVersion.matches("[0-9]{4}[a-z]+")
                    && installedVersion.compareTo(header[0])>=0){
                data=Collections.emptyMap();
                return;
            }
            Map<String,CivilRules> pending=new HashMap<>();
            String line;
            while((line=reader.readLine())!=null){
                int tab=line.indexOf('\t');
                if(tab<=0)throw new IOException("时区规则无法读取");
                CivilRules entry=new CivilRules(line.substring(tab+1));
                for(String name:line.substring(0,tab).split("\\|"))pending.put(name,entry);
            }
            data=pending;
        }
    }
    static ZoneRules forZone(String canonical,ZoneId system){
        CivilRules local=data.get(canonical);
        return local==null?system.getRules():local.resolve();
    }
    private ZoneRules resolve(){
        ZoneRules ready=rules;
        return ready==null?parse():ready;
    }
    private synchronized ZoneRules parse(){
        if(rules!=null)return rules;
        List<ZoneOffsetTransition> walls=new ArrayList<>(),standards=new ArrayList<>();
        ZoneOffset firstWall=null,firstStandard=null,wall=null,standard=null;
        for(String piece:encoded.split(",")){
            String[] values=piece.split(":");
            long epoch=Long.parseLong(values[0]);
            int seconds=Integer.parseInt(values[1]),dst=Integer.parseInt(values[2]);
            ZoneOffset next=ZoneOffset.ofTotalSeconds(seconds);
            ZoneOffset nextStandard=ZoneOffset.ofTotalSeconds(seconds-dst);
            if(wall==null){firstWall=next;firstStandard=nextStandard;}
            else{
                if(!next.equals(wall))walls.add(change(epoch,wall,next));
                if(!nextStandard.equals(standard))standards.add(change(epoch,standard,nextStandard));
            }
            wall=next;
            standard=nextStandard;
        }
        rules=ZoneRules.of(firstStandard,firstWall,standards,walls,Collections.emptyList());
        encoded=null;
        return rules;
    }
    private static ZoneOffsetTransition change(long at,ZoneOffset before,ZoneOffset after){
        return ZoneOffsetTransition.of(LocalDateTime.ofEpochSecond(at,0,before),before,after);
    }
    static Instant earlier(Instant a,Instant b){return a==null?b:b==null||a.isBefore(b)?a:b;}
}
