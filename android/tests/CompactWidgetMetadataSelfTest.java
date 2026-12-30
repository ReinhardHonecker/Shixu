package com.tritime.app;

import java.time.Instant;

/** Pure-JVM tests; Android's date formatter itself is verified by device instrumentation. */
public final class CompactWidgetMetadataSelfTest {
    private static int checks;
    private static Instant at(String value) { return Instant.parse(value); }
    private static void check(boolean condition, String name) {
        if (!condition) throw new AssertionError(name);
        checks++;
    }
    private static void pattern(int zone,String instant,String suffix,String name) {
        String actual=CompactWidgetMetadata.datePattern(zone,at(instant));
        check(actual.equals("M月d日 EEE '· "+suffix+"'"),name+": "+actual);
    }
    private static void transition(String instant,String expected,String name) {
        check(at(expected).equals(CompactWidgetMetadata.nextTransition(at(instant))),name);
    }
    public static void main(String[] args) {
        check(TimeEngine.zone(2).getId().equals("America/Los_Angeles"),"The third zone must be Los Angeles");
        pattern(0,"2026-10-25T20:35:23Z","UTC+08:00 标准时","China standard metadata on its next local date");
        pattern(0,"2026-07-01T00:00:00Z","UTC+08:00 标准时","China does not acquire current summer time");
        pattern(0,"1988-07-01T00:00:00Z","UTC+09:00 夏令时","Historical China follows real rules");
        pattern(1,"2026-01-01T12:00:00Z","UTC+02:00 标准时","Finland winter");
        pattern(1,"2026-07-01T12:00:00Z","UTC+03:00 夏令时","Finland summer");
        pattern(1,"2026-03-29T00:59:59Z","UTC+02:00 标准时","Finland before spring gap");
        pattern(1,"2026-03-29T01:00:00Z","UTC+03:00 夏令时","Finland at spring gap");
        pattern(1,"2026-10-25T00:59:59Z","UTC+03:00 夏令时","Finland first repeated hour");
        pattern(1,"2026-10-25T01:00:00Z","UTC+02:00 标准时","Finland second repeated hour");
        pattern(2,"2026-01-01T12:00:00Z","UTC−08:00 标准时","Los Angeles winter Unicode offset");
        pattern(2,"2026-07-01T12:00:00Z","UTC−07:00 夏令时","Los Angeles summer");
        pattern(2,"2026-03-08T09:59:59Z","UTC−08:00 标准时","Los Angeles before spring gap");
        pattern(2,"2026-03-08T10:00:00Z","UTC−07:00 夏令时","Los Angeles at spring gap");
        pattern(2,"2026-11-01T08:59:59Z","UTC−07:00 夏令时","Los Angeles first repeated hour");
        pattern(2,"2026-11-01T09:00:00Z","UTC−08:00 标准时","Los Angeles second repeated hour");
        transition("2026-01-01T00:00:00Z","2026-03-08T10:00:00Z","LA spring precedes Finland spring");
        transition("2026-03-08T10:00:00Z","2026-03-29T01:00:00Z","An exact transition schedules the next one");
        transition("2026-03-29T01:00:00Z","2026-10-25T01:00:00Z","Finland autumn is next after both spring changes");
        transition("2026-10-25T00:59:59Z","2026-10-25T01:00:00Z","The imminent Finland transition is selected");
        transition("2026-10-25T01:00:00Z","2026-11-01T09:00:00Z","LA autumn follows Finland autumn");
        transition("2026-11-01T09:00:00Z","2027-03-14T10:00:00Z","After LA autumn schedule next year's LA spring");
        check(CompactWidgetMetadata.quotedLiteral("O'Brien").equals("'O''Brien'"),"Literal apostrophes are escaped for Android DateFormat");
        String format=CompactWidgetMetadata.datePattern(2,at("2026-11-01T09:00:00Z"));
        String dateFields=format.substring(0,format.indexOf('\''));
        check(!dateFields.contains("Z")&&!dateFields.contains("X"),"No unsupported zone format designator appears outside quotes");
        boolean rejected=false;
        try { CompactWidgetMetadata.datePattern(3,Instant.EPOCH); } catch(IllegalArgumentException expected) { rejected=true; }
        check(rejected,"Unknown zone is rejected instead of silently using a system default");
        System.out.println("PASS: "+checks+" compact widget metadata checks");
    }
}
