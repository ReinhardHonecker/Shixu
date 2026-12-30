package com.tritime.app;

import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.ZoneOffset;
import java.time.ZonedDateTime;
import java.util.TimeZone;

/** Deterministic JVM regression checks; run with scripts/test-core.ps1. */
public final class TimeEngineSelfTest {
    private static int passed;
    private static void check(boolean condition,String name){if(!condition)throw new AssertionError(name);passed++;}
    private static void eq(Object expected,Object actual,String name){check(expected.equals(actual),name+" expected="+expected+" actual="+actual);}
    private static void fails(Runnable action,String name){try{action.run();}catch(IllegalArgumentException expected){passed++;return;}throw new AssertionError(name+" should reject");}
    private static ZonedDateTime r(String wall,int zone,boolean later){return TimeEngine.resolve(LocalDateTime.parse(wall),zone,later);}
    public static void main(String[] args){
        ZonedDateTime china=r("2026-01-01T12:00",0,false);
        eq(Instant.parse("2026-01-01T04:00:00Z"),china.toInstant(),"China UTC conversion");
        eq(LocalDateTime.parse("2026-01-01T06:00"),TimeEngine.at(china.toInstant(),1).toLocalDateTime(),"Helsinki winter");
        eq(LocalDateTime.parse("2025-12-31T20:00"),TimeEngine.at(china.toInstant(),2).toLocalDateTime(),"Western previous year");
        eq("−1 天",TimeEngine.dayDelta(china.toLocalDate(),TimeEngine.at(china.toInstant(),2).toLocalDate()),"previous date marker");

        LocalDateTime westernGap=LocalDateTime.parse("2026-03-08T02:30");
        check(TimeEngine.offsets(westernGap,2).isEmpty(),"Western spring gap detected");
        eq(LocalDateTime.parse("2026-03-08T03:30"),TimeEngine.resolve(westernGap,2,false).toLocalDateTime(),"Western gap preserves minutes");
        eq(Instant.parse("2026-03-08T10:30:00Z"),TimeEngine.resolve(westernGap,2,false).toInstant(),"Los Angeles gap uses Western UTC instant");
        check(TimeEngine.gapWarning(westernGap,2).contains("02:30")&&TimeEngine.gapWarning(westernGap,2).contains("03:30"),"gap warning original/effective times");
        LocalDateTime finGap=LocalDateTime.parse("2026-03-29T03:30");
        eq(LocalDateTime.parse("2026-03-29T04:30"),TimeEngine.resolve(finGap,1,false).toLocalDateTime(),"Helsinki gap preserves minutes");
        check(TimeEngine.gapWarning(LocalDateTime.parse("2026-03-29T04:30"),1)==null,"valid time no gap warning");

        ZonedDateTime westernFirst=r("2026-11-01T01:30",2,false),westernSecond=r("2026-11-01T01:30",2,true);
        check(TimeEngine.ambiguous(westernFirst.toLocalDateTime(),2),"Western overlap detected");
        eq(ZoneOffset.ofHours(-7),westernFirst.getOffset(),"Western earlier PDT");
        eq(ZoneOffset.ofHours(-8),westernSecond.getOffset(),"Western later PST");
        eq(Instant.parse("2026-11-01T08:30:00Z"),westernFirst.toInstant(),"Los Angeles first overlap UTC");
        eq(Instant.parse("2026-11-01T09:30:00Z"),westernSecond.toInstant(),"Los Angeles second overlap UTC");
        eq(ZoneOffset.ofHours(-8),r("2026-01-01T12:00",2,false).getOffset(),"Los Angeles winter PST");
        eq(ZoneOffset.ofHours(-7),r("2026-07-01T12:00",2,false).getOffset(),"Los Angeles summer PDT");
        eq(Duration.ofHours(1),Duration.between(westernFirst.toInstant(),westernSecond.toInstant()),"Western overlap instant separation");
        check(!TimeEngine.laterOccurrence(westernFirst),"actual current first occurrence retained");check(TimeEngine.laterOccurrence(westernSecond),"actual current second occurrence retained");
        eq(Duration.ofHours(1),TimeEngine.elapsed(westernFirst,westernSecond),"same wall separate occurrences valid interval");
        eq(Duration.ZERO,TimeEngine.localElapsed(westernFirst.toInstant(),westernSecond.toInstant(),2),"overlap zero local span");
        ZonedDateTime finFirst=r("2026-10-25T03:30",1,false),finSecond=r("2026-10-25T03:30",1,true);
        eq(ZoneOffset.ofHours(3),finFirst.getOffset(),"Finland first EEST");
        eq(ZoneOffset.ofHours(2),finSecond.getOffset(),"Finland second EET");
        eq(Duration.ofHours(1),TimeEngine.elapsed(finFirst,finSecond),"Finland overlap separation");

        ZonedDateTime springA=r("2026-03-08T01:30",2,false),springB=r("2026-03-08T03:30",2,false);
        eq(Duration.ofHours(1),TimeEngine.elapsed(springA,springB),"spring actual duration");
        eq(Duration.ofHours(2),TimeEngine.localElapsed(springA.toInstant(),springB.toInstant(),2),"spring local duration");
        eq(Duration.ofHours(1),TimeEngine.localElapsed(springA.toInstant(),springB.toInstant(),0),"China no spring transition");
        ZonedDateTime fallA=r("2026-11-01T00:30",2,false),fallB=r("2026-11-01T02:30",2,false);
        eq(Duration.ofHours(3),TimeEngine.elapsed(fallA,fallB),"fall actual duration");
        eq(Duration.ofHours(2),TimeEngine.localElapsed(fallA.toInstant(),fallB.toInstant(),2),"fall local duration");
        fails(()->TimeEngine.elapsed(fallB,fallA),"reversed interval");fails(()->TimeEngine.elapsed(fallA,fallA),"zero interval");

        TimeEngine.validateDate(LocalDate.of(1970,1,1));passed++;TimeEngine.validateDate(LocalDate.of(2100,12,31));passed++;
        fails(()->TimeEngine.validateDate(LocalDate.of(1969,12,31)),"year lower bound");fails(()->TimeEngine.validateDate(LocalDate.of(2101,1,1)),"year upper bound");
        LocalDate today=LocalDate.of(2026,10,25);
        eq(today.atStartOfDay(),TimeEngine.sliderWall(today,0),"slider 00");
        eq(today.atTime(12,0),TimeEngine.sliderWall(today,720),"slider noon");
        eq(today.atTime(23,59),TimeEngine.sliderWall(today,1439),"slider last minute");
        eq(today.plusDays(1).atStartOfDay(),TimeEngine.sliderWall(today,1440),"slider 24 next midnight");
        fails(()->TimeEngine.sliderWall(today,-1),"slider negative");fails(()->TimeEngine.sliderWall(today,1441),"slider too high");
        fails(()->TimeEngine.sliderWall(LocalDate.of(2100,12,31),1440),"slider respects year limit");
        eq("+3 天",TimeEngine.dayDelta(today,today.plusDays(3)),"multi-day positive marker");
        eq("−4 天",TimeEngine.dayDelta(today,today.minusDays(4)),"multi-day negative marker");
        eq("同日",TimeEngine.dayDelta(today,today),"same day marker");
        eq(11,TimeEngine.REFERENCE_TIME.length,"11 original reference anchors");
        eq("07:30",TimeEngine.REFERENCE_TIME[1],"China 07:30 preserved");eq(2,TimeEngine.REFERENCE_ZONE[7],"Western source preserved");
        eq("17:30",TimeEngine.REFERENCE_TIME[9],"Finland 17:30 preserved");

        ZonedDateTime historicalChina=r("1988-07-01T12:00",0,false);
        eq(ZoneOffset.ofHours(9),historicalChina.getOffset(),"historical China DST is not hardcoded +8");eq("夏令时",TimeEngine.season(historicalChina),"historical China DST label");
        eq(ZoneOffset.ofHours(8),r("1988-01-01T12:00",0,false).getOffset(),"historical China standard offset");
        eq("UTC−08:00",TimeEngine.utcOffset(ZoneOffset.ofHours(-8)),"negative UTC offset");eq("UTC+05:30",TimeEngine.utcOffset(ZoneOffset.ofHoursMinutes(5,30)),"half hour UTC offset");
        eq("1 天 2 小时 3 分钟",TimeEngine.duration(Duration.ofMinutes(1563)),"duration format");eq("−1 小时",TimeEngine.duration(Duration.ofHours(-1)),"negative local span format");eq("0 分钟",TimeEngine.duration(Duration.ZERO),"zero duration format");
        check(TimeEngine.copyText(china.toInstant(),china.toLocalDate()).contains("洛杉矶"),"copy includes all cities");
        TimeZone original=TimeZone.getDefault();
        try{TimeZone.setDefault(TimeZone.getTimeZone("UTC"));eq(-1,TimeEngine.systemSource(),"unsupported local zone unmarked");eq(0,TimeEngine.defaultSource(),"unsupported local zone falls back China");TimeZone.setDefault(TimeZone.getTimeZone("Europe/Helsinki"));eq(1,TimeEngine.systemSource(),"Finland local zone");TimeZone.setDefault(TimeZone.getTimeZone("US/Pacific"));eq(2,TimeEngine.systemSource(),"Western alias local zone");TimeZone.setDefault(TimeZone.getTimeZone("America/Los_Angeles"));eq(2,TimeEngine.systemSource(),"Los Angeles canonical local zone");TimeZone.setDefault(TimeZone.getTimeZone("America/New_York"));eq(-1,TimeEngine.systemSource(),"New York must not be marked as local Los Angeles");}finally{TimeZone.setDefault(original);}
        System.out.println("PASS: "+passed+" deterministic TimeEngine checks");
    }
}
