package com.tritime.app;

import java.time.Instant;
import java.time.ZonedDateTime;
import java.time.zone.ZoneOffsetTransition;
import java.util.Objects;

/** Date pattern for Android TextClock, plus the next time its quoted zone suffix changes. */
public final class CompactWidgetMetadata {
    private CompactWidgetMetadata() { }

    /**
     * Date fields stay live in the launcher. The exact UTC/Chinese-season suffix is a literal:
     * android.text.format.DateFormat does not support SimpleDateFormat's Z/XXX patterns.
     * Refresh this pattern at a zone transition and on system clock/time-zone changes.
     */
    public static String datePattern(int zone, Instant now) {
        Objects.requireNonNull(now, "now");
        ZonedDateTime local = TimeEngine.at(now, zone);
        String suffix = "· " + TimeEngine.utcOffset(local.getOffset()) + " " + TimeEngine.season(local,zone);
        return "M月d日 EEE " + quotedLiteral(suffix);
    }

    /** Earliest transition strictly after now among the three real zone-rule databases. */
    public static Instant nextTransition(Instant now) {
        Objects.requireNonNull(now, "now");
        Instant earliest = null;
        for (int i = 0; i < 3; i++) {
            ZoneOffsetTransition transition=TimeEngine.city(i).rules().nextTransition(now);
            if(transition!=null)earliest=CivilRules.earlier(earliest,transition.getInstant());
            ZoneOffsetTransition nativeChange=TimeEngine.zone(i).getRules().nextTransition(now);
            if(nativeChange!=null)earliest=CivilRules.earlier(earliest,nativeChange.getInstant());
        }
        return earliest;
    }

    static String quotedLiteral(String value) {
        return "'" + Objects.requireNonNull(value, "value").replace("'", "''") + "'";
    }
}
