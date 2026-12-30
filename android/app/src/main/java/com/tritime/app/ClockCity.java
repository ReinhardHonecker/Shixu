package com.tritime.app;

import java.time.ZoneId;
import java.time.Instant;
import java.time.ZoneOffset;
import java.time.ZonedDateTime;
import java.time.zone.ZoneRules;
import java.util.Locale;

/** A place and its civil time rules are different identities (Beijing and Shanghai, for example). */
public final class ClockCity {
    public final String key, name, region, shortName, canonicalId, fallbackId;
    public final ZoneId zone;
    private final String indexed, words;
    public ClockCity(String key, String city, String region, String iana, String shortName, String aliases) {
        this(key,city,region,iana,shortName,aliases,iana,iana);
    }
    ClockCity(String key,String city,String region,String iana,String shortName,String aliases,String canonical,String fallback){
        canonicalId=canonical;
        fallbackId=fallback;
        this.key=key;
        this.name=city;
        this.region=region;
        this.shortName=shortName;
        zone=ZoneId.of(iana);
        String labels=city+" "+region+" "+iana+" "+aliases;
        indexed=normalize(labels);
        words=" "+labels.toLowerCase(Locale.ROOT).replace(',', ' ')+" ";
    }
    boolean matchesSystem(String id){
        return canonicalId.equals(id)||zone.getId().equals(id)||fallbackId.equals(id);
    }
    ZoneRules rules(){return CivilRules.forZone(canonicalId,zone);}
    ZonedDateTime at(Instant instant){
        ZonedDateTime local=instant.atZone(zone);
        ZoneOffset expected=rules().getOffset(instant);
        return expected.equals(local.getOffset())?local:instant.atZone(expected);
    }
    String launcherZone(Instant now){
        ZoneOffset target=rules().getOffset(now);
        java.util.TimeZone clock=java.util.TimeZone.getTimeZone(zone.getId());
        // TextClock runs in another process. When its rules lag, use the correct
        // GMT offset and re-evaluate it at the next device or bundled transition.
        if(clock.getOffset(now.toEpochMilli())==target.getTotalSeconds()*1000)return zone.getId();
        return target.equals(ZoneOffset.UTC)?"GMT":"GMT"+target.getId();
    }
    public String label(){return region.equals(name)?name:region+" · "+name;}
    public String widgetLabel(){return region.length()+name.length()>8?name:label();}
    static String normalize(String input){
        return input.trim().toLowerCase(Locale.ROOT).replace(" ","").replace("_","")
            .replace('−','-').replace('＋','+').replace('：',':');
    }
    int match(String text, String offset, Instant at){
        if(offset!=null)return normalize(TimeEngine.utcOffset(rules().getOffset(at))).equals(offset)?0:99;
        if(normalize(name).equals(text)||normalize(zone.getId()).equals(text))return 0;
        if(words.contains(" "+text+" "))return 1;
        if(words.contains(" "+text))return 2;
        return indexed.contains(text)?3:99;
    }
}
