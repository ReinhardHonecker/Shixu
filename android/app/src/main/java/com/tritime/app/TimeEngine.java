package com.tritime.app;

import java.time.DateTimeException;
import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.time.ZoneId;
import java.time.ZoneOffset;
import java.time.ZonedDateTime;
import java.time.format.DateTimeFormatter;
import java.time.temporal.ChronoUnit;
import java.time.zone.ZoneOffsetTransition;
import java.util.List;
import java.util.Locale;

/** Pure java.time engine with a versioned IANA fallback for older devices. */
public final class TimeEngine {
    private TimeEngine() { }
    public static final ZoneId BEIJING = ZoneId.of("Asia/Shanghai");
    private static volatile ClockCity[] selected = defaults();
    private static final String[] PRIMARY_TIMES = {"06:00","08:00","09:00","10:00","12:00","14:00","16:00","18:00","20:00","22:00","23:00"};

    public static ClockCity[] defaults(){
        return new ClockCity[]{
            new ClockCity("china","北京","中国","Asia/Shanghai","北京","Beijing"),
            new ClockCity("finland","赫尔辛基","芬兰","Europe/Helsinki","赫尔辛基","Helsinki"),
            new ClockCity("western","洛杉矶","美西","America/Los_Angeles","洛杉矶","Los Angeles")
        };
    }
    static void validateSelection(ClockCity[] cities){
        if(cities==null || cities.length!=3)throw new IllegalArgumentException("需要三个城市");
        for(int i=0;i<3;i++){
            if(cities[i]==null)throw new IllegalArgumentException("当前设备不支持所选城市");
            for(int j=0;j<i;j++)if(cities[i].key.equals(cities[j].key))throw new IllegalArgumentException("请选择不同的城市");
        }
    }
    static void select(ClockCity[] cities){
        validateSelection(cities);
        selected=cities.clone();
    }
    public static ClockCity city(int index){
        if(index<0 || index>=3)throw new IllegalArgumentException("请选择有效时区");
        return selected[index];
    }
    public static ClockCity[] selection(){return selected.clone();}
    public static boolean isDefault(){
        ClockCity[] cities=selected;
        return cities[0].key.equals("china")&&cities[1].key.equals("finland")&&cities[2].key.equals("western");
    }
    static int slotFor(String key,int fallback){
        for(int i=0;i<3;i++)if(city(i).key.equals(key))return i;
        return Math.max(0,Math.min(2,fallback));
    }
    /** Version 3.0 only stored positions in the original, immutable city order. */
    static String savedSourceCity(String key,int storedIndex){
        if(key!=null || storedIndex<0 || storedIndex>=3)return key;
        return defaults()[storedIndex].key;
    }
    static int referenceZone(int n){return isDefault()?REFERENCE_ZONE[n]:0;}
    static String referenceTime(int n){return isDefault()?REFERENCE_TIME[n]:PRIMARY_TIMES[n];}
    public static final DateTimeFormatter DATE = DateTimeFormatter.ofPattern("yyyy-MM-dd", Locale.ROOT);
    public static final DateTimeFormatter TIME = DateTimeFormatter.ofPattern("HH:mm", Locale.ROOT);
    public static final DateTimeFormatter STAMP = DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm", Locale.ROOT);
    public static final int[] REFERENCE_ZONE = {0,0,0,0,0,0,0,2,2,1,1};
    public static final String[] REFERENCE_TIME = {"06:00","07:30","08:30","11:30","14:00","17:30","22:00","00:00","10:00","17:30","10:00"};

    public static ZoneId zone(int index) { return city(index).zone; }
    public static void validateDate(LocalDate date) {
        if (date.getYear() < 1970 || date.getYear() > 2100) throw new IllegalArgumentException("请选择 1970—2100 年的日期");
    }
    public static int defaultSource() {
        int detected=systemSource();return detected<0?0:detected;
    }
    static String canonicalSystemZone(){
        String id=ZoneId.systemDefault().getId();
        if(id.equals("PRC")||id.equals("Asia/Chongqing")||id.equals("Asia/Chungking")||id.equals("Asia/Harbin"))return "Asia/Shanghai";
        if(id.equals("US/Pacific")||id.equals("US/Pacific-New"))return "America/Los_Angeles";
        if(id.equals("US/Eastern"))return "America/New_York";

        if(id.equals("UTC")||id.equals("GMT"))return "Etc/UTC";
        return id;
    }
    /** Report the matching zone, never infer a city solely from its current UTC offset. */
    public static int systemSource() {
        String id=canonicalSystemZone();
        for(int i=0;i<3;i++)if(city(i).matchesSystem(id))return i;
        if(id.equals("Europe/Mariehamn"))for(int i=0;i<3;i++)if(city(i).matchesSystem("Europe/Helsinki"))return i;
        return -1;
    }
    public static List<ZoneOffset> offsets(LocalDateTime wall, int source) {
        validateDate(wall.toLocalDate());
        return city(source).rules().getValidOffsets(wall);
    }
    public static boolean ambiguous(LocalDateTime wall, int source) { return offsets(wall,source).size() > 1; }
    public static boolean laterOccurrence(ZonedDateTime moment) {
        List<ZoneOffset> offsets=moment.getZone().getRules().getValidOffsets(moment.toLocalDateTime());
        return offsets.size()>1 && moment.getOffset().equals(offsets.get(offsets.size()-1));
    }
    static boolean laterOccurrence(ZonedDateTime moment,int slot) {
        List<ZoneOffset> valid=city(slot).rules().getValidOffsets(moment.toLocalDateTime());
        return valid.size()>1 && moment.getOffset().equals(valid.get(valid.size()-1));
    }
    static LocalDate today(int slot){return at(Instant.now(),slot).toLocalDate();}
    public static LocalDateTime effectiveWall(LocalDateTime wall, int source) {
        List<ZoneOffset> offsets = offsets(wall,source);
        if (!offsets.isEmpty()) return wall;
        ZoneOffsetTransition transition = city(source).rules().getTransition(wall);
        if(transition==null || !transition.isGap())throw new IllegalArgumentException("无法解析这个时间，请重新选择日期和时间。");
        LocalDateTime adjusted=wall.plus(transition.getDuration());
        validateDate(adjusted.toLocalDate());
        return adjusted;
    }
    public static String gapWarning(LocalDateTime wall,int source) {
        LocalDateTime effective=effectiveWall(wall,source);
        return wall.equals(effective)?null:city(source).name+"时区跳变："+STAMP.format(wall)+" 不存在，已顺延为 "+STAMP.format(effective)+"，保留输入的分钟。";
    }
    public static ZonedDateTime resolve(LocalDateTime wall, int source, boolean later) {
        LocalDateTime effective=effectiveWall(wall,source);
        List<ZoneOffset> offsets = offsets(effective,source);
        return at(effective.toInstant(offsets.get(later ? offsets.size()-1 : 0)),source);
    }
    public static LocalDateTime sliderWall(LocalDate today, int minute) {
        validateDate(today);
        if (minute < 0 || minute > 1440) throw new IllegalArgumentException("滑块范围为 00:00—24:00");
        LocalDateTime wall = today.atStartOfDay().plusMinutes(minute);
        validateDate(wall.toLocalDate());
        return wall;
    }
    public static ZonedDateTime at(Instant instant, int target) { return city(target).at(instant); }
    public static String utcOffset(ZoneOffset offset) {
        int seconds=offset.getTotalSeconds();
        return String.format(Locale.ROOT,"UTC%s%02d:%02d",seconds<0?"−":"+",Math.abs(seconds)/3600,(Math.abs(seconds)%3600)/60)+(seconds%60==0?"":String.format(Locale.ROOT,":%02d",Math.abs(seconds)%60));
    }
    public static String dayDelta(LocalDate source, LocalDate target) {
        long days=ChronoUnit.DAYS.between(source,target);
        return days==0 ? "同日" : (days>0 ? "+" : "−")+Math.abs(days)+" 天";
    }
    public static String weekday(LocalDate date) { return new String[]{"周一","周二","周三","周四","周五","周六","周日"}[date.getDayOfWeek().getValue()-1]; }
    public static String season(ZonedDateTime moment) { return moment.getZone().getRules().isDaylightSavings(moment.toInstant()) ? "夏令时" : "标准时"; }
    static String season(ZonedDateTime moment,int slot){
        return city(slot).rules().getDaylightSavings(moment.toInstant()).isNegative()
            ? "标准时":city(slot).rules().isDaylightSavings(moment.toInstant())?"夏令时":"标准时";
    }
    public static String duration(Duration value) {
        long total=value.toMinutes(), abs=Math.abs(total), days=abs/1440,hours=(abs%1440)/60,minutes=abs%60;
        String text=(days>0?days+" 天 ":"")+(hours>0?hours+" 小时 ":"")+(minutes>0?minutes+" 分钟":"");
        return (total<0?"−":"")+(text.trim().isEmpty()?"0 分钟":text.trim());
    }
    public static Duration elapsed(ZonedDateTime start,ZonedDateTime end) {
        Duration value=Duration.between(start.toInstant(),end.toInstant());
        if(value.isNegative() || value.isZero()) throw new IllegalArgumentException("结束时刻须晚于开始时刻，请检查日期、时间和重复时刻选择。");
        return value;
    }
    public static Duration localElapsed(Instant start, Instant end, int target) { return Duration.between(at(start,target).toLocalDateTime(),at(end,target).toLocalDateTime()); }
    public static String copyText(Instant instant,LocalDate sourceDate) {
        StringBuilder text=new StringBuilder("时序 · 三地时间\n");
        for(int i=0;i<3;i++) { ZonedDateTime z=at(instant,i); text.append(city(i).label()).append("  ").append(STAMP.format(z)).append("  ").append(utcOffset(z.getOffset())).append("  ").append(dayDelta(sourceDate,z.toLocalDate())).append('\n'); }
        return text.toString().trim();
    }
}
