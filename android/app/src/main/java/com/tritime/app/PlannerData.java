package com.tritime.app;

import java.time.LocalDate;
import java.time.Instant;
import java.time.ZoneId;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.HashSet;
import java.util.List;
import java.util.Locale;
import java.util.Set;
import java.util.UUID;

/** Date-only planner rules shared by the Android UI, database and widgets. */
public final class PlannerData {
    private PlannerData(){}
    public static final ZoneId BEIJING=ZoneId.of("Asia/Shanghai");
    public static final class Course {
        public String id="",title="",location="",folder="";
        public int weekday=1,startMinute=540,endMinute=600,firstWeek=1,lastWeek=14,weekPattern=0;
        public LocalDate semesterStart=LocalDate.now(BEIJING).with(java.time.DayOfWeek.MONDAY);
    }
    public static final class Task {
        public String id="",title="",notes="";
        public LocalDate date=LocalDate.now(BEIJING);
        public boolean important,completed;
    }
    public static final class Agenda {
        public String id,title,location="",notes="",detail="";
        public LocalDate date;
        public int startMinute=-1,endMinute=-1;
        public boolean course,important,completed;
    }
    public static final class Bundle {
        public final List<Course> courses=new ArrayList<>();
        public final List<Task> tasks=new ArrayList<>();
    }
    private static String text(String value,String field,int max,boolean required){
        String result=value==null?"":value.trim();
        if((required&&result.isEmpty())||result.length()>max)throw new IllegalArgumentException(field+"为空或过长");
        for(int i=0;i<result.length();i++){
            char c=result.charAt(i);
            if((c<32&&c!='\n'&&c!='\r'&&c!='\t')||c==0xfffe||c==0xffff)throw new IllegalArgumentException(field+"包含无效字符");
            if(Character.isHighSurrogate(c)){if(i+1>=result.length()||!Character.isLowSurrogate(result.charAt(++i)))throw new IllegalArgumentException(field+"包含无效字符");}
            else if(Character.isLowSurrogate(c))throw new IllegalArgumentException(field+"包含无效字符");
        }
        return result;
    }
    private static String id(String value){
        String result=value==null?"":value.trim();
        if(result.isEmpty())return UUID.randomUUID().toString();
        if(!result.matches("[A-Za-z0-9][A-Za-z0-9._:-]{0,99}"))throw new IllegalArgumentException("记录ID无效");
        return result;
    }
    public static LocalDate validDate(LocalDate value){if(value==null||value.getYear()<1900||value.getYear()>2100)throw new IllegalArgumentException("日期应在1900至2100年之间");return value;}
    static void validateSemesterEdit(Course previous,LocalDate proposed){
        validDate(proposed);
        if(proposed.getDayOfWeek()!=java.time.DayOfWeek.MONDAY &&
           (previous==null || !proposed.equals(previous.semesterStart)))
            throw new IllegalArgumentException("学期起始日请选择第一周的周一。");
    }
    public static Course validate(Course value){
        if(value==null)throw new IllegalArgumentException("课程不能为空");
        value.id=id(value.id);value.title=text(value.title,"课程标题",300,true);value.location=text(value.location,"地点",300,false);value.folder=text(value.folder,"关联文件夹",1024,false);validDate(value.semesterStart);
        if(value.weekday<1||value.weekday>7||value.startMinute<0||value.startMinute>=value.endMinute||value.endMinute>1440)throw new IllegalArgumentException("课程星期或起止时间无效");
        if(value.firstWeek<1||value.lastWeek>60||value.firstWeek>value.lastWeek||value.weekPattern<0||value.weekPattern>2)throw new IllegalArgumentException("课程周次或单双周无效");
        return value;
    }
    public static Task validate(Task value){
        if(value==null)throw new IllegalArgumentException("事项不能为空");
        value.id=id(value.id);value.title=text(value.title,"事项标题",300,true);value.notes=text(value.notes,"备注",4000,false);validDate(value.date);return value;
    }
    public static void validate(Bundle data){
        if(data==null||data.tasks.size()>5000||data.courses.size()>2000)throw new IllegalArgumentException("日程数量过多或数据为空");
        Set<String> ids=new HashSet<>();
        for(Task item:data.tasks){validate(item);if(!ids.add(item.id))throw new IllegalArgumentException("记录ID重复");}
        for(Course item:data.courses){validate(item);if(!ids.add(item.id))throw new IllegalArgumentException("记录ID重复");}
    }
    public static Course copy(Course source){Course x=new Course();x.id=source.id;x.title=source.title;x.location=source.location;x.folder=source.folder;x.weekday=source.weekday;x.startMinute=source.startMinute;x.endMinute=source.endMinute;x.semesterStart=source.semesterStart;x.firstWeek=source.firstWeek;x.lastWeek=source.lastWeek;x.weekPattern=source.weekPattern;return x;}
    public static Task copy(Task source){Task x=new Task();x.id=source.id;x.title=source.title;x.notes=source.notes;x.date=source.date;x.important=source.important;x.completed=source.completed;return x;}
    private static int weekFor(Course item,LocalDate day){
        long elapsed=ChronoUnit.DAYS.between(item.semesterStart,day);
        if(elapsed<0||day.getDayOfWeek().getValue()!=item.weekday)return 0;
        int week=(int)(elapsed/7)+1;
        return week>=item.firstWeek && week<=item.lastWeek &&
            (item.weekPattern==0||item.weekPattern==(week%2==1?1:2))?week:0;
    }
    // The month grid only needs membership. Do not format, allocate and sort
    // complete agendas for 42 dates, or load the notes of unrelated tasks.
    static Set<LocalDate> markedDays(List<Course> courses,List<Task> tasks,LocalDate first,int days){
        Set<LocalDate> marked=new HashSet<>();
        LocalDate limit=first.plusDays(days);
        for(Task task:tasks)if(!task.date.isBefore(first)&&task.date.isBefore(limit)
            && task.date.getYear()>=1900&&task.date.getYear()<=2100)marked.add(task.date);
        for(Course c:courses){
            int shift=(c.weekday-first.getDayOfWeek().getValue()+7)%7;
            for(LocalDate d=first.plusDays(shift);d.isBefore(limit);d=d.plusWeeks(1))
                if(d.getYear()>=1900 && d.getYear()<=2100 && weekFor(c,d)>0)marked.add(d);
        }
        return marked;
    }
    static Instant nextRefresh(Instant now,List<Agenda> agenda){
        LocalDate today=now.atZone(BEIJING).toLocalDate();
        Instant next=today.plusDays(1).atStartOfDay(BEIJING).toInstant();
        for(Agenda item:agenda){
            if(!item.course||!today.equals(item.date))continue;
            Instant end=today.atStartOfDay().plusMinutes(item.endMinute).atZone(BEIJING).toInstant();
            if(end.isAfter(now)&&end.isBefore(next))next=end;
        }
        return next;
    }
    public static List<Agenda> agenda(List<Course> courses,List<Task> tasks,LocalDate date){
        validDate(date);List<Agenda> result=new ArrayList<>();
        for(Course item:courses){
            int week=weekFor(item,date);
            if(week==0)continue;
            Agenda x=new Agenda();x.id=item.id;x.title=item.title;x.location=item.location;x.date=date;x.startMinute=item.startMinute;x.endMinute=item.endMinute;x.course=true;
            x.detail=formatTime(x.startMinute)+"–"+formatTime(x.endMinute)+(x.location.isEmpty()?"":" · "+x.location)+" · 第"+week+"周";result.add(x);
        }
        for(Task item:tasks)if(item.date.equals(date)){Agenda x=new Agenda();x.id=item.id;x.title=item.title;x.notes=item.notes;x.detail=item.notes;x.date=date;x.important=item.important;x.completed=item.completed;result.add(x);}
        result.sort(Comparator.comparing((Agenda x)->!x.course).thenComparingInt(x->x.startMinute).thenComparing(x->x.completed).thenComparing(x->!x.important).thenComparing(x->x.title).thenComparing(x->x.id));return result;
    }
    public static String formatTime(int minute){if(minute<0||minute>1440)throw new IllegalArgumentException("时间无效");return String.format(Locale.ROOT,"%02d:%02d",minute/60,minute%60);}
    public static int parseTime(String value){if(value==null||!value.matches("[0-9]{1,2}:[0-9]{2}"))throw new IllegalArgumentException("时间请使用 HH:mm");String[] parts=value.split(":");int h=Integer.parseInt(parts[0]),m=Integer.parseInt(parts[1]);if(h>24||m>59||(h==24&&m!=0))throw new IllegalArgumentException("时间无效");return h*60+m;}
    // NUL cannot occur in a validated XML field. Imported folder links are
    // local-only metadata, not part of a cross-device course identity.
    static String taskKey(Task x){return "E\0"+x.date+"\0"+x.title+"\0"+x.important+"\0"+x.completed+"\0"+x.notes;}
    static String courseKey(Course x){return "C\0"+x.title+"\0"+x.weekday+"\0"+x.startMinute+"\0"+x.endMinute+"\0"+x.semesterStart+"\0"+x.firstWeek+"\0"+x.lastWeek+"\0"+x.weekPattern+"\0"+x.location;}
}
