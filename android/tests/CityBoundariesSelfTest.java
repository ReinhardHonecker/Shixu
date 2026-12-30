package com.tritime.app;

import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.ZoneOffset;
import java.time.ZonedDateTime;

/** JDK17 纯 JVM 离线自检：不依赖设备、当前时间或外部库，断言失败即抛异常。 */
public final class CityBoundariesSelfTest {
    private static final ZoneOffset NPT = ZoneOffset.ofHoursMinutes(5, 45);
    private static final ZoneOffset LHST = ZoneOffset.ofHoursMinutes(10, 30);
    private static final ZoneOffset LHDT = ZoneOffset.ofHours(11);
    private static int passed;

    public static void main(String[] args) {
        ClockCity[] saved = TimeEngine.defaults();
        try {
            final Instant t = Instant.parse("2024-01-15T06:00:00Z");
            TimeEngine.select(new ClockCity[]{ktm(), lhi(), kir()});
            check("加德满都 +05:45 偏移与本地时间", () -> {
                ZonedDateTime z = TimeEngine.at(t, 0);
                eq(NPT, z.getOffset(), "偏移");
                eq(LocalDateTime.parse("2024-01-15T11:45"), z.toLocalDateTime(), "本地时间");
            });
            check("加德满都 resolve 反解回同一瞬时", () -> eq(t,
                    TimeEngine.resolve(LocalDateTime.parse("2024-01-15T11:45"), 0, true).toInstant(), "瞬时"));
            check("豪勋爵岛 7 月标准时 +10:30", () -> eq(LHST,
                    TimeEngine.at(Instant.parse("2024-07-15T00:00:00Z"), 1).getOffset(), "偏移"));
            check("豪勋爵岛 1 月夏令时 +11:00（半小时制）", () -> eq(LHDT,
                    TimeEngine.at(t, 1).getOffset(), "偏移"));
            check("豪勋爵岛 2024-04-07 01:45 重叠：较早 +11:00、较晚 +10:30", () -> {
                LocalDateTime wall = LocalDateTime.parse("2024-04-07T01:45");
                ZonedDateTime early = TimeEngine.resolve(wall, 1, false);
                ZonedDateTime late = TimeEngine.resolve(wall, 1, true);
                eq(LHDT, early.getOffset(), "较早偏移");
                eq(LHST, late.getOffset(), "较晚偏移");
                eq(30L, Duration.between(early, late).toMinutes(), "两次间隔分钟");
            });
            check("copyText 含三座城市名", () -> {
                String text = TimeEngine.copyText(t, LocalDate.parse("2024-01-15"));
                for (String name : new String[]{"加德满都", "豪勋爵岛", "基里巴斯"}) {
                    if (!text.contains(name)) {
                        throw new AssertionError("copyText 缺少 " + name + "：" + text);
                    }
                }
            });

            TimeEngine.select(new ClockCity[]{pago(), kir(), ktm()});
            check("基里巴斯 +14:00 与美属萨摩亚 -11:00 同一瞬时本地时间", () -> {
                Instant u = Instant.parse("2024-01-01T10:00:00Z");
                eq(LocalDateTime.parse("2024-01-02T00:00"), TimeEngine.at(u, 1).toLocalDateTime(), "基里巴斯");
                eq(LocalDateTime.parse("2023-12-31T23:00"), TimeEngine.at(u, 0).toLocalDateTime(), "美属萨摩亚");
            });
            check("dayDelta 自 2023-12-31 到 2024-01-02 = +2 天", () -> eq("+2 天",
                    TimeEngine.dayDelta(LocalDate.parse("2023-12-31"), LocalDate.parse("2024-01-02")), "天数"));
        } finally {
            TimeEngine.select(saved);
        }
        System.out.println("CityBoundariesSelfTest: " + passed + " 条断言全部通过");
    }

    private static void check(String name, Runnable body) {
        body.run();
        passed++;
        System.out.println("[OK] " + name);
    }

    private static void eq(Object expected, Object actual, String what) {
        if (!expected.equals(actual)) {
            throw new AssertionError(what + " 期望 " + expected + "，实际 " + actual);
        }
    }

    private static ClockCity city(String key, String name, String iana) {
        return new ClockCity(key, name, "离线自检", iana, key.toUpperCase(), name + "," + key);
    }

    private static ClockCity ktm() {
        return city("kathmandu", "加德满都", "Asia/Kathmandu");
    }

    private static ClockCity lhi() {
        return city("lordhowe", "豪勋爵岛", "Australia/Lord_Howe");
    }

    private static ClockCity kir() {
        return city("kiritimati", "基里巴斯", "Pacific/Kiritimati");
    }

    private static ClockCity pago() {
        return city("pago", "美属萨摩亚", "Pacific/Pago_Pago");
    }
}
