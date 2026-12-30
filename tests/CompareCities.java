package com.tritime.app;
import java.time.*;
import java.nio.file.*;
import java.util.*;
class CompareCities {
    public static void main(String[] args)throws Exception{
        CivilRules.install(Files.newInputStream(Paths.get("shared/clock-data/transitions.bin")),"2024a");
        ClockDirectory cities=new ClockDirectory(Files.newBufferedReader(Paths.get("shared/clock-data/cities.tsv")));
        int count=0;
        String last="";
        try(var source=Files.newBufferedReader(Paths.get(args[0]))){
            String line;
            while((line=source.readLine())!=null){
                String[] field=line.split("\t");
                ClockCity city=cities.city(field[0]);
                if(!field[0].equals(last)){
                    ClockCity[] trio=new ClockCity[3];trio[0]=city;int n=1;
                    for(ClockCity choice:TimeEngine.defaults())if(!choice.key.equals(city.key)&&n<3)trio[n++]=choice;
                    TimeEngine.select(trio);last=field[0];
                }
                Instant instant=Instant.ofEpochSecond(Long.parseLong(field[1]));
                ZonedDateTime local=TimeEngine.at(instant,0);
                if(local.getOffset().getTotalSeconds()!=Integer.parseInt(field[2]))throw new AssertionError("Offset differs "+line);
                if(TimeEngine.season(local,0).equals("夏令时")!=field[4].equals("1"))throw new AssertionError("Summer label differs "+line);
                Instant resolved=TimeEngine.resolve(local.toLocalDateTime(),0,field[3].equals("1")).toInstant();
                if(!resolved.equals(instant))throw new AssertionError("Reverse differs "+line+" actual "+resolved);
                count++;
            }
        }
        System.out.println("Android Java core: "+count+" offsets, seasonal labels and local-time round trips match IANA snapshots.");
    }
}
