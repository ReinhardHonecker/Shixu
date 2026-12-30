package com.tritime.app;

import java.time.Instant;
import java.time.LocalDate;
import java.util.Arrays;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

/** Synthetic JVM-only regression coverage for PlannerData.markedDays and PlannerData.nextRefresh. */
public final class AgendaBoundarySelfTest {
    private static int checks;
    private static final LocalDate START=LocalDate.of(2026,12,7);
    private static final List<PlannerData.Course> NO_COURSES=List.of();
    private static final List<PlannerData.Task> NO_TASKS=List.of();
    private static void check(boolean value,String message){if(!value)throw new AssertionError(message);checks++;}
    private static PlannerData.Course course(String id,int weekday,int start,int end,LocalDate semesterStart,int firstWeek,int lastWeek,int pattern){
        PlannerData.Course x=new PlannerData.Course();x.id=id;x.title="合成课程 "+id;x.weekday=weekday;x.startMinute=start;x.endMinute=end;x.semesterStart=semesterStart;x.firstWeek=firstWeek;x.lastWeek=lastWeek;x.weekPattern=pattern;return x;
    }
    private static PlannerData.Task task(String id,LocalDate date,boolean completed){PlannerData.Task x=new PlannerData.Task();x.id=id;x.title="合成事项 "+id;x.date=date;x.completed=completed;return x;}
    private static PlannerData.Agenda slot(LocalDate date,int start,int end,boolean course){PlannerData.Agenda x=new PlannerData.Agenda();x.id="agenda-"+date+"-"+start;x.title="合成日程";x.date=date;x.startMinute=start;x.endMinute=end;x.course=course;return x;}
    private static Set<LocalDate> dates(LocalDate... values){return new HashSet<>(Arrays.asList(values));}
    private static void same(Set<LocalDate> actual,Set<LocalDate> expected,String message){
        if(actual==null||!actual.equals(expected))throw new AssertionError(message+" expected="+expected+" actual="+actual);
        checks++;
    }
    private static void same(Instant actual,String expected,String message){
        if(actual==null||!actual.equals(Instant.parse(expected)))throw new AssertionError(message+" expected="+expected+" actual="+actual);
        checks++;
    }
    private static void oracle(List<PlannerData.Course> courses,List<PlannerData.Task> tasks,LocalDate first,int days){
        Set<LocalDate> expected=new HashSet<>();
        for(int i=0;i<days;i++){
            LocalDate day=first.plusDays(i);
            if(day.getYear()>=1900&&day.getYear()<=2100&&!PlannerData.agenda(courses,tasks,day).isEmpty())expected.add(day);
        }
        same(PlannerData.markedDays(courses,tasks,first,days),expected,"markedDays must match the legacy agenda oracle day by day.");
    }
    private static void yearBoundaryPatterns(){
        LocalDate first=LocalDate.of(2026,12,1),dec6=LocalDate.of(2026,12,6),dec9=LocalDate.of(2026,12,9),dec31=LocalDate.of(2026,12,31),jan1=LocalDate.of(2027,1,1),jan3=LocalDate.of(2027,1,3),jan25=LocalDate.of(2027,1,25),jan26=LocalDate.of(2027,1,26);
        List<PlannerData.Course> courses=Arrays.asList(course("all",4,540,630,START,1,6,0),course("odd",5,540,630,START,1,6,1),course("even",5,660,750,START,1,6,2));
        List<PlannerData.Task> tasks=Arrays.asList(task("pre-semester",dec6,false),task("dec9",dec9,false),task("done-dec31",dec31,true),task("jan1",jan1,false),task("done-jan3",jan3,true),task("jan3-b",jan3,false),task("before-range",LocalDate.of(2026,11,30),false),task("last-day",jan25,false),task("exclusive-end",jan26,false));
        Set<LocalDate> expected=dates(dec6,dec9,LocalDate.of(2026,12,10),LocalDate.of(2026,12,11),LocalDate.of(2026,12,17),LocalDate.of(2026,12,18),LocalDate.of(2026,12,24),LocalDate.of(2026,12,25),dec31,jan1,jan3,LocalDate.of(2027,1,7),LocalDate.of(2027,1,8),LocalDate.of(2027,1,14),LocalDate.of(2027,1,15),jan25);
        Set<LocalDate> actual=PlannerData.markedDays(courses,tasks,first,56);
        same(actual,expected,"Cross-year marks must honour week ranges, completion and same-day deduplication.");
        check(actual.contains(LocalDate.of(2026,12,10))&&actual.contains(LocalDate.of(2027,1,14))&&!actual.contains(LocalDate.of(2027,1,21))&&!actual.contains(LocalDate.of(2026,12,3)),"Only the configured first through last weeks mark course days.");
        check(actual.contains(dec31)&&actual.contains(jan3)&&!actual.contains(jan26)&&!actual.contains(LocalDate.of(2026,11,30)),"Completed tasks count and the range is half-open.");
        same(PlannerData.markedDays(List.of(courses.get(1)),NO_TASKS,START,42),dates(LocalDate.of(2026,12,11),LocalDate.of(2026,12,25),LocalDate.of(2027,1,8)),"Odd-week pattern marks weeks 1, 3 and 5 only.");
        same(PlannerData.markedDays(List.of(courses.get(2)),NO_TASKS,START,42),dates(LocalDate.of(2026,12,18),LocalDate.of(2027,1,1),LocalDate.of(2027,1,15)),"Even-week pattern marks weeks 2, 4 and 6 only.");
        oracle(courses,tasks,first,56);
    }
    private static void leapYear(){
        LocalDate start=LocalDate.of(2028,2,21),leap=LocalDate.of(2028,2,29),mar1=LocalDate.of(2028,3,1),mar6=LocalDate.of(2028,3,6);
        List<PlannerData.Course> courses=List.of(course("leap-tuesday",2,600,690,start,1,2,0));
        List<PlannerData.Task> tasks=Arrays.asList(task("mar1",mar1,false),task("mar6",mar6,true));
        same(PlannerData.markedDays(courses,tasks,start,14),dates(LocalDate.of(2028,2,22),leap,mar1),"Leap-day and post-leap course/task dates are marked exactly.");
        oracle(courses,tasks,start,14);
    }
    private static void calendarPadding(){
        LocalDate lowerFirst=LocalDate.of(1899,12,31),jan1=LocalDate.of(1900,1,1),jan8=LocalDate.of(1900,1,8),jan15=LocalDate.of(1900,1,15),jan22=LocalDate.of(1900,1,22),feb10=LocalDate.of(1900,2,10);
        List<PlannerData.Course> lowerCourses=List.of(course("lower",1,540,630,jan1,1,4,0));
        List<PlannerData.Task> lowerTasks=Arrays.asList(task("jan2",LocalDate.of(1900,1,2),false),task("feb10",feb10,true),task("exclusive-end",LocalDate.of(1900,2,11),false));
        Set<LocalDate> lower=PlannerData.markedDays(lowerCourses,lowerTasks,lowerFirst,42);
        same(lower,dates(jan1,LocalDate.of(1900,1,2),jan8,jan15,jan22,feb10),"The January 1900 calendar grid keeps only in-year course/task days.");
        check(!lower.contains(LocalDate.of(1900,1,29))&&lower.stream().allMatch(day->day.getYear()==1900),"Week five is beyond lastWeek and 1899 padding is omitted.");
        oracle(lowerCourses,lowerTasks,lowerFirst,42);

        LocalDate dec6=LocalDate.of(2100,12,6),dec13=LocalDate.of(2100,12,13),dec20=LocalDate.of(2100,12,20),dec25=LocalDate.of(2100,12,25),dec27=LocalDate.of(2100,12,27),dec31=LocalDate.of(2100,12,31);
        List<PlannerData.Course> upperCourses=List.of(course("upper",1,540,630,dec6,1,5,0));
        List<PlannerData.Task> upperTasks=Arrays.asList(task("dec25",dec25,true),task("dec31",dec31,false));
        Set<LocalDate> upper=PlannerData.markedDays(upperCourses,upperTasks,LocalDate.of(2100,11,29),42);
        same(upper,dates(dec6,dec13,dec20,dec25,dec27,dec31),"The December 2100 calendar grid keeps only in-year course/task days.");
        check(!upper.contains(LocalDate.of(2101,1,3))&&upper.stream().allMatch(day->day.getYear()==2100),"A valid course occurrence in 2101 padding is omitted.");
        oracle(upperCourses,upperTasks,LocalDate.of(2100,11,29),42);
    }
    private static void emptyAndMultiplicity(){
        LocalDate day=LocalDate.of(2026,1,5);
        same(PlannerData.markedDays(NO_COURSES,NO_TASKS,day,31),dates(),"Empty planner data marks no days.");
        List<PlannerData.Task> tasks=Arrays.asList(task("done",day,true),task("open",day,false));
        same(PlannerData.markedDays(NO_COURSES,tasks,day,3),dates(day),"Completed tasks still mark their date and multiple entries collapse into one day.");
        oracle(NO_COURSES,tasks,day,3);
    }
    private static void strictEndpointAndOverlap(){
        LocalDate day=LocalDate.of(2026,1,5);
        Instant now=Instant.parse("2026-01-05T04:00:00Z");
        List<PlannerData.Agenda> mixed=Arrays.asList(slot(day,810,840,true),slot(day,600,720,true),slot(day,-1,-1,false),slot(day,720,780,true),slot(day.plusDays(1),480,540,true),slot(day,705,750,true),slot(day,540,660,true),slot(day.minusDays(1),1380,1410,true));
        same(PlannerData.nextRefresh(now,mixed),"2026-01-05T04:30:00Z","Earliest strictly-later course end wins in an unordered overlapping agenda.");
        same(PlannerData.nextRefresh(now,Arrays.asList(slot(day,540,660,true),slot(day,600,720,true),slot(day,-1,-1,false))),"2026-01-05T16:00:00Z","A course ending exactly at now is over and plain tasks give no end time.");
        same(PlannerData.nextRefresh(Instant.parse("2026-01-05T12:00:00Z"),Arrays.asList(slot(day,1380,1440,true),slot(day,1140,1200,true),slot(day,1200,1380,true),slot(day,-1,-1,false))),"2026-01-05T15:00:00Z","An earlier course end beats both a 24:00 course and the midnight fallback.");
        same(PlannerData.nextRefresh(Instant.parse("2026-01-05T15:30:00Z"),Arrays.asList(slot(day,1380,1440,true),slot(day,1200,1380,true))),"2026-01-05T16:00:00Z","A 24:00 course end equals the next Beijing midnight.");
    }
    private static void beijingDayBoundary(){
        LocalDate day=LocalDate.of(2026,1,5);
        PlannerData.Course night=course("night",1,1380,1440,day,1,1,0);
        List<PlannerData.Agenda> today=PlannerData.agenda(List.of(night),NO_TASKS,day);
        check(today.size()==1&&today.get(0).course&&today.get(0).endMinute==1440,"Synthetic 24:00 course is scheduled on its Beijing date.");
        same(PlannerData.nextRefresh(Instant.parse("2026-01-05T15:59:59Z"),today),"2026-01-05T16:00:00Z","At 23:59:59 Beijing the 24:00 course ends one second later at Beijing midnight.");
        Instant after=Instant.parse("2026-01-05T16:00:00Z");
        same(PlannerData.nextRefresh(after,today),"2026-01-06T16:00:00Z","At 16:00Z Beijing already rolled to the next day, so the following Beijing midnight is returned.");
        PlannerData.Course morning=course("morning",2,480,540,day,1,1,0);
        List<PlannerData.Agenda> nextDay=PlannerData.agenda(List.of(morning),NO_TASKS,day.plusDays(1));
        check(nextDay.size()==1&&nextDay.get(0).date.equals(day.plusDays(1)),"Synthetic next-day course is scheduled in week one.");
        same(PlannerData.nextRefresh(after,Arrays.asList(today.get(0),nextDay.get(0))),"2026-01-06T01:00:00Z","At 16:00Z Beijing today's course ends at 01:00Z, before the midnight fallback.");
    }
    private static void taskOnlyAgenda(){
        LocalDate day=LocalDate.of(2026,1,5);
        Instant now=Instant.parse("2026-01-05T03:00:00Z");
        List<PlannerData.Agenda> tasksOnly=PlannerData.agenda(NO_COURSES,Arrays.asList(task("a",day,false),task("b",day,true)),day);
        check(tasksOnly.size()==2&&!tasksOnly.get(0).course&&!tasksOnly.get(1).course&&tasksOnly.get(0).endMinute==-1,"Task-only agenda entries carry no invented times.");
        same(PlannerData.nextRefresh(now,tasksOnly),"2026-01-05T16:00:00Z","A task-only agenda refreshes at the next Beijing midnight.");
        same(PlannerData.nextRefresh(now,List.of()),"2026-01-05T16:00:00Z","An empty agenda refreshes at the next Beijing midnight.");
    }
    public static void main(String[] args){
        try{
            yearBoundaryPatterns();leapYear();calendarPadding();emptyAndMultiplicity();
            strictEndpointAndOverlap();beijingDayBoundary();taskOnlyAgenda();
        }catch(AssertionError failure){throw failure;}
        catch(RuntimeException failure){throw new AssertionError("Unexpected exception in synthetic regression test.",failure);}
        System.out.println("PASS: "+checks);
    }
}
