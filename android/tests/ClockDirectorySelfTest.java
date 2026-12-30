package com.tritime.app;

import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.TimeZone;

public final class ClockDirectorySelfTest {
    static int passed;
    private static void check(boolean ok,String title){if(!ok)throw new AssertionError(title);passed++;}
    private static void invalid(Runnable action){try{action.run();}catch(IllegalArgumentException e){passed++;return;}throw new AssertionError("Invalid city ID/order accepted");}
    public static void main(String[] args)throws Exception{
        CivilRules.install(Files.newInputStream(Paths.get(args[0]).resolveSibling("transitions.bin")),"2024a");
        ClockDirectory directory=new ClockDirectory(Files.newBufferedReader(Paths.get(args[0]),StandardCharsets.UTF_8));
        Instant winter=Instant.parse("2026-01-01T16:30:00Z"),summer=Instant.parse("2026-07-01T16:30:00Z");
        check(directory.available.size()>=450,"Expected a comprehensive local catalogue");
        for(String word:new String[]{"纽约","NYC","New York","niuyue","America/New_York"}){
            List<ClockCity> found=directory.search(word,winter);
            check(!found.isEmpty()&&found.get(0).key.equals("usnyc"),"New York lookup by "+word);
        }
        check(directory.search("UTC+5:45",winter).contains(directory.city("npktm")),"Nepal by fractional offset");
        check(directory.search("UTC−8",winter).contains(directory.city("western")),"Los Angeles in winter");
        check(!directory.search("utc-08:00",summer).contains(directory.city("western")),"Los Angeles in summer");
        check(directory.search("UTC+0545",winter).contains(directory.city("npktm")),"Compact offset query");
        ClockCity[] defaults=TimeEngine.defaults();
        ClockCity[] changed=ClockDirectory.replace(defaults,0,directory.city("western"));
        check(changed[2].key.equals("china")&&defaults[0].key.equals("china"),"Swap does not mutate the initial selection");
        invalid(()->directory.decode("china|china|western"));
        invalid(()->directory.decode("china|obsolete|western"));
        invalid(()->directory.decode("china|western"));
        invalid(()->directory.decode("china|finland|western|usnyc"));
        TimeZone old=TimeZone.getDefault();
        try{
            TimeEngine.select(directory.decode("western|finland|china"));
            String legacySingle=TimeEngine.savedSourceCity(null,2);
            String legacyInterval=TimeEngine.savedSourceCity(null,0);
            check("western".equals(legacySingle)&&TimeEngine.slotFor(legacySingle,2)==0,"3.0 single source follows Los Angeles after a pre-converter swap");
            check("china".equals(legacyInterval)&&TimeEngine.slotFor(legacyInterval,0)==2,"3.0 interval source independently follows Beijing");
            check("finland".equals(TimeEngine.savedSourceCity(null,1)),"Legacy middle clock identity");
            check(TimeEngine.savedSourceCity(null,-1)==null&&TimeEngine.savedSourceCity(null,3)==null,"Fresh or invalid positions never imply a legacy source");
            check(TimeEngine.slotFor(TimeEngine.savedSourceCity("finland",0),0)==1,"Current key wins over saved position");
            TimeZone.setDefault(TimeZone.getTimeZone("Asia/Shanghai"));
            check(TimeEngine.slotFor(TimeEngine.savedSourceCity(null,-1),TimeEngine.defaultSource())==2,"New installs use the local city in its current position");
            check(TimeEngine.resolve(java.time.LocalDateTime.parse("2026-11-01T01:30"),TimeEngine.slotFor(legacySingle,2),true)
                .toInstant().equals(Instant.parse("2026-11-01T09:30:00Z")),"Moved legacy source keeps the second occurrence in Los Angeles");
            TimeEngine.select(directory.decode("china|finland|usnyc"));
            int replacement=TimeEngine.slotFor(legacySingle,2);
            check(replacement==2&&!legacySingle.equals(TimeEngine.city(replacement).key),"A removed source falls back by slot with a detectable change of city");
            TimeEngine.select(directory.decode("cnsha|sgsin|china"));
            TimeZone.setDefault(TimeZone.getTimeZone("Asia/Shanghai"));
            check(directory.local(TimeEngine.selection()).key.equals("cnsha"),"Local action prefers an already chosen matching city");
            TimeZone.setDefault(TimeZone.getTimeZone("Asia/Calcutta"));
            check(directory.local(directory.decode("inccu|gblon|western")).key.equals("inccu"),"Legacy zone ID is still recognized");
            check(TimeEngine.zone(0).equals(TimeEngine.zone(2))&&!TimeEngine.city(0).key.equals(TimeEngine.city(2).key),"Separate cities can share civil rules");
            String copy=TimeEngine.copyText(winter,LocalDate.of(2026,1,1));
            check(copy.contains("上海")&&copy.contains("新加坡")&&copy.contains("北京")&&!copy.contains("洛杉矶"),"No stale copied labels");
            TimeEngine.select(directory.decode("western|jptyo|npktm"));
            check(TimeEngine.at(winter,0).getDayOfMonth()==1&&winter.atZone(TimeEngine.BEIJING).getDayOfMonth()==2,"Agenda remains in Beijing when primary display clock changes");
            TimeZone.setDefault(TimeZone.getTimeZone("US/Pacific"));
            check(TimeEngine.systemSource()==0,"Legacy aliases follow the city, not its old index");
            check(TimeEngine.slotFor("jptyo",0)==1,"Source can follow a moved city");
            check(ClockDirectory.encode(TimeEngine.selection()).equals("western|jptyo|npktm"),"Stable keys round-trip");
            check(TimeEngine.referenceZone(10)==0,"Custom daily references follow the primary city");
            check(CompactWidgetMetadata.datePattern(2,winter).contains("UTC+05:45"),"Compact suffix uses current clock");
            TimeEngine.select(directory.decode("npktm|sgsin|jptyo"));
            check(CompactWidgetMetadata.nextTransition(winter)==null,"No legacy DST refresh remains for non-DST cities");
            TimeEngine.select(directory.decode("usnyc|npktm|sgsin"));
            check(CompactWidgetMetadata.nextTransition(winter).equals(Instant.parse("2026-03-08T07:00:00Z")),"DST refresh follows the newly selected city");
            check(TimeEngine.resolve(java.time.LocalDateTime.parse("2026-03-08T02:35"),0,false).getHour()==3,"Gap follows the selected region");
            TimeEngine.select(directory.decode("wsapw|cuhav|caedm"));
            java.time.LocalDateTime skipped=java.time.LocalDateTime.parse("2011-12-30T12:00");
            java.time.ZonedDateTime adjusted=TimeEngine.resolve(skipped,0,false);
            check(adjusted.toLocalDate().equals(LocalDate.of(2011,12,31)), "Samoa skips one day");
            check(TimeEngine.copyText(adjusted.toInstant(),adjusted.toLocalDate()).split("\\n")[1].contains("同日"),"The adjusted source is always the same day");
            Instant winter26=Instant.parse("2026-12-13T10:00:00Z");
            check(TimeEngine.at(winter26,1).getOffset().getTotalSeconds()==-14400,"IANA 2026f Havana extension");
            check(TimeEngine.at(winter26,2).getOffset().getTotalSeconds()==-21600,"Edmonton permanent offset");
            check(TimeEngine.resolve(TimeEngine.at(winter26,2).toLocalDateTime(),2,false).toInstant().equals(winter26),"Offset correction applies both ways");
            for(ClockCity z:directory.available){
                check(z.at(winter26).toInstant().equals(winter26),"No accidental UTC shifts for "+z.key);
                check(java.util.TimeZone.getTimeZone(z.launcherZone(winter26)).getOffset(winter26.toEpochMilli())==z.at(winter26).getOffset().getTotalSeconds()*1000,"Launcher agrees with app "+z.key);
            }
        }finally{TimeZone.setDefault(old);TimeEngine.select(defaults);}
        System.out.println("PASS: "+passed+" offline city catalogue and live selection checks.");
    }
}
