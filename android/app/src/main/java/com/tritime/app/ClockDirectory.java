package com.tritime.app;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.Reader;
import java.time.DateTimeException;
import java.time.Instant;
import java.time.ZoneId;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** Shared TSV is bundled with both builds. Never silently turn an unknown city into GMT. */
public final class ClockDirectory {
    private static final Pattern OFFSET=Pattern.compile("^(?:utc|gmt)?([+-])(\\d{1,2})(?::?(\\d{2}))?$");
    private final Map<String,ClockCity> index=new HashMap<>();
    public final List<ClockCity> available;
    public ClockDirectory(Reader source)throws IOException {
        List<ClockCity> list=new ArrayList<>();
        Set<String> supported=ZoneId.getAvailableZoneIds();
        try(BufferedReader reader=new BufferedReader(source)){
            String line;
            while((line=reader.readLine())!=null){
                if(line.isEmpty()||line.charAt(0)=='#')continue;
                String[] fields=line.split("\t",-1);
                if(fields.length!=8)throw new IOException("城市目录格式无效");
                String id=supported.contains(fields[3])?fields[3]:fields[7];
                if(!supported.contains(id))continue;
                try{
                    ClockCity city=new ClockCity(fields[0],fields[1],fields[2],id,fields[5],fields[6]+" "+fields[3]+" "+fields[7],fields[3],fields[7]);
                    if(index.put(city.key,city)!=null)throw new IOException("城市目录有重复项");
                    list.add(city);
                }catch(DateTimeException ignored){/* A newer time zone may be missing from an old OS. */}
            }
        }
        for(ClockCity original:TimeEngine.defaults())if(!index.containsKey(original.key))throw new IOException("当前系统的时区数据不完整");
        available=Collections.unmodifiableList(list);
    }
    public ClockCity city(String key){return index.get(key);}
    public ClockCity[] decode(String keys){
        String[] values=keys.split("\\|",-1);
        if(values.length!=3)throw new IllegalArgumentException("需要三个城市");
        ClockCity[] restored=new ClockCity[3];
        for(int i=0;i<3;i++)restored[i]=index.get(values[i]);
        TimeEngine.validateSelection(restored);
        return restored;
    }
    public static String encode(ClockCity[] cities){
        TimeEngine.validateSelection(cities);
        return cities[0].key+"|"+cities[1].key+"|"+cities[2].key;
    }
    public static ClockCity[] replace(ClockCity[] cities,int slot,ClockCity city){
        if(slot<0||slot>=3||city==null)throw new IllegalArgumentException("请选择位置和城市");
        ClockCity[] next=cities.clone();
        for(int i=0;i<3;i++)if(next[i].key.equals(city.key)){next[i]=cities[slot];break;}
        next[slot]=city;
        TimeEngine.validateSelection(next);
        return next;
    }
    public ClockCity local(ClockCity[] draft){
        String id=TimeEngine.canonicalSystemZone();
        for(ClockCity city:draft)if(city.matchesSystem(id))return city;
        if(id.equals("Europe/Mariehamn"))for(ClockCity city:draft)if(city.matchesSystem("Europe/Helsinki"))return city;
        for(ClockCity city:available)if(city.matchesSystem(id))return city;
        return null;
    }
    public List<ClockCity> search(String input,Instant now){
        String text=ClockCity.normalize(input);
        if(text.isEmpty())return available;
        Matcher matcher=OFFSET.matcher(text);
        String offset=null;
        if(matcher.matches()){
            int hours=Integer.parseInt(matcher.group(2));
            int minutes=matcher.group(3)==null?0:Integer.parseInt(matcher.group(3));
            if(hours>14 || minutes>=60)return Collections.emptyList();
            offset=String.format(Locale.ROOT,"utc%s%02d:%02d",hours+minutes==0?"+":matcher.group(1),hours,minutes);
        }
        List<List<ClockCity>> ranks=new ArrayList<>(4);
        for(int i=0;i<4;i++)ranks.add(new ArrayList<>());
        for(ClockCity city:available){
            int score=city.match(text,offset,now);
            if(score<ranks.size())ranks.get(score).add(city);
        }
        List<ClockCity> results=new ArrayList<>();
        for(List<ClockCity> rank:ranks)results.addAll(rank);
        return results;
    }
}
