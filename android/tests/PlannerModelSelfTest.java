package com.tritime.app;

import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

/** Synthetic date-only and desktop-interchange contracts, with no device or personal data. */
public final class PlannerModelSelfTest {
    private static int checks;
    private static final LocalDate MONDAY=LocalDate.of(2026,1,5);
    private static void check(boolean value,String message){if(!value)throw new AssertionError(message);checks++;}
    private static void invalid(Runnable action){boolean failed=false;try{action.run();}catch(IllegalArgumentException expected){failed=true;}check(failed,"Invalid planner input must be rejected.");}
    private static PlannerData.Course course(String id,int weekday){
        PlannerData.Course x=new PlannerData.Course();x.id=id;x.title="合成课程 "+id;x.location="测试地点";x.folder="";x.weekday=weekday;x.startMinute=540;x.endMinute=630;x.semesterStart=MONDAY;x.firstWeek=1;x.lastWeek=4;return x;
    }
    private static PlannerData.Task task(String id,LocalDate date){PlannerData.Task x=new PlannerData.Task();x.id=id;x.title="合成事项 "+id;x.date=date;return x;}
    private static void validation(){
        PlannerData.Course legacy=course("legacy",1);
        legacy.semesterStart=MONDAY.plusDays(1);
        PlannerData.validateSemesterEdit(legacy,legacy.semesterStart);
        PlannerData.validateSemesterEdit(legacy,MONDAY);
        invalid(()->PlannerData.validateSemesterEdit(legacy,MONDAY.plusDays(2)));
        invalid(()->PlannerData.validateSemesterEdit(null,MONDAY.plusDays(1)));
        check(legacy.semesterStart.equals(MONDAY.plusDays(1)),"Old semester can be kept without moving the schedule.");
        invalid(()->PlannerData.validate((PlannerData.Course)null));invalid(()->PlannerData.validate((PlannerData.Task)null));invalid(()->PlannerData.validate((PlannerData.Bundle)null));
        PlannerData.Course x=course("generated",1);x.id="";check(!PlannerData.validate(x).id.isEmpty(),"A new edited course receives an ID.");
        for(int bad:new int[]{0,8}){PlannerData.Course c=course("day",bad);invalid(()->PlannerData.validate(c));}
        PlannerData.Course c=course("bounds",1);c.startMinute=-1;invalid(()->PlannerData.validate(c));c.startMinute=630;invalid(()->PlannerData.validate(c));c.startMinute=540;c.endMinute=1441;invalid(()->PlannerData.validate(c));
        c.endMinute=1440;check(PlannerData.validate(c).endMinute==1440,"Courses may end at 24:00.");
        c.firstWeek=0;invalid(()->PlannerData.validate(c));c.firstWeek=5;c.lastWeek=4;invalid(()->PlannerData.validate(c));c.firstWeek=1;c.lastWeek=61;invalid(()->PlannerData.validate(c));c.lastWeek=4;c.weekPattern=3;invalid(()->PlannerData.validate(c));
        c.weekPattern=0;c.semesterStart=LocalDate.of(1899,12,31);invalid(()->PlannerData.validate(c));c.semesterStart=LocalDate.of(2101,1,1);invalid(()->PlannerData.validate(c));
        c.semesterStart=MONDAY;c.title="  ";invalid(()->PlannerData.validate(c));c.title="x".repeat(301);invalid(()->PlannerData.validate(c));c.title="标题";c.id="_invalid";invalid(()->PlannerData.validate(c));
        PlannerData.Task t=task("note",MONDAY);t.title="\u0001";invalid(()->PlannerData.validate(t));t.title="\ud800";invalid(()->PlannerData.validate(t));t.title=" 合成事项 😀 ";t.notes="备注";
        check(PlannerData.validate(t).title.equals("合成事项 😀"),"Valid Unicode is preserved while outer whitespace is normalized.");
        t.notes="x".repeat(4001);invalid(()->PlannerData.validate(t));t.notes="";t.date=null;invalid(()->PlannerData.validate(t));
        PlannerData.Bundle b=new PlannerData.Bundle();b.courses.add(course("duplicate",1));b.tasks.add(task("duplicate",MONDAY));invalid(()->PlannerData.validate(b));
    }
    private static void recurrence(){
        PlannerData.Course friday=course("friday",5);friday.firstWeek=2;friday.lastWeek=3;
        List<PlannerData.Course> courses=Arrays.asList(friday);List<PlannerData.Task> tasks=new ArrayList<>();
        check(PlannerData.agenda(courses,tasks,MONDAY.minusDays(3)).isEmpty(),"Dates before the semester are excluded.");
        check(PlannerData.agenda(courses,tasks,MONDAY.plusDays(4)).isEmpty(),"Week before the configured first week is excluded.");
        check(PlannerData.agenda(courses,tasks,MONDAY.plusDays(11)).size()==1,"The first configured week is inclusive.");
        check(PlannerData.agenda(courses,tasks,MONDAY.plusDays(18)).size()==1,"The last configured week is inclusive.");
        check(PlannerData.agenda(courses,tasks,MONDAY.plusDays(25)).isEmpty(),"Week after the last configured week is excluded.");
        check(PlannerData.agenda(courses,tasks,MONDAY.plusDays(12)).isEmpty(),"Course weekday is respected.");
        friday.firstWeek=1;friday.lastWeek=4;friday.weekPattern=1;
        check(PlannerData.agenda(courses,tasks,MONDAY.plusDays(4)).size()==1 && PlannerData.agenda(courses,tasks,MONDAY.plusDays(11)).isEmpty(),"Odd-week patterns count the semester's first week as one.");
        friday.weekPattern=2;check(PlannerData.agenda(courses,tasks,MONDAY.plusDays(4)).isEmpty() && PlannerData.agenda(courses,tasks,MONDAY.plusDays(11)).size()==1,"Even-week patterns respect semester numbering.");
        PlannerData.Course sunday=course("sunday",7);check(PlannerData.agenda(Arrays.asList(sunday),tasks,MONDAY.plusDays(6)).size()==1,"Sunday maps to ISO weekday seven.");
        PlannerData.Course later=course("later",1);later.startMinute=720;later.endMinute=780;
        PlannerData.Task regular=task("regular",MONDAY),important=task("important",MONDAY),complete=task("complete",MONDAY);important.important=true;complete.completed=true;complete.important=true;
        List<PlannerData.Agenda> sorted=PlannerData.agenda(Arrays.asList(later,course("early",1)),Arrays.asList(complete,regular,important,task("elsewhere",MONDAY.plusDays(1))),MONDAY);
        check(sorted.size()==5 && sorted.get(0).id.equals("early") && sorted.get(1).id.equals("later"),"Timed courses appear first in start-time order.");
        check(sorted.get(2).id.equals("important") && sorted.get(3).id.equals("regular") && sorted.get(4).id.equals("complete"),"Untimed incomplete priorities precede completed tasks.");
        check(sorted.get(2).startMinute==-1 && !sorted.get(2).course,"Date-only tasks never receive invented times.");
        check(sorted.get(0).date.equals(MONDAY) && sorted.get(0).detail.contains("09:00"),"Agenda details carry the selected date and full time span.");
        PlannerData.Course copy=PlannerData.copy(later);copy.title="修改副本";check(!later.title.equals(copy.title),"Course edits do not mutate the source through a shared record.");
        PlannerData.Task taskCopy=PlannerData.copy(important);taskCopy.completed=true;check(!important.completed,"Task copies preserve independent completion state.");
    }
    private static void transfer(){
        PlannerData.Bundle empty=new PlannerData.Bundle();PlannerData.Bundle e=WorkspaceTransfer.parse(WorkspaceTransfer.toXml(empty));check(e.courses.isEmpty()&&e.tasks.isEmpty(),"An empty planner round-trips.");
        PlannerData.Bundle data=new PlannerData.Bundle();PlannerData.Course c=course("course-roundtrip",7);c.title="合成 <课程> & \"引号\"";c.folder="C:/synthetic folder";c.endMinute=1440;c.weekPattern=2;data.courses.add(c);
        PlannerData.Task t=task("task-roundtrip",MONDAY);t.title="事项 & < > ' \" 😀";t.notes="第一行\n第二行\t&<\r结束";t.important=true;t.completed=true;data.tasks.add(t);
        String xml=WorkspaceTransfer.toXml(data);PlannerData.Bundle round=WorkspaceTransfer.parse(xml);
        check(WorkspaceTransfer.parse("\ufeff"+xml).tasks.size()==1,"UTF-8 text decoded with a leading BOM remains importable.");
        check(round.courses.size()==1 && round.tasks.size()==1,"Both planner record types round-trip.");
        check(round.courses.get(0).weekday==7 && round.courses.get(0).endMinute==1440 && round.courses.get(0).weekPattern==2,"Desktop Sunday, midnight and week-pattern fields are preserved.");
        check(round.courses.get(0).title.equals(c.title)&&round.courses.get(0).folder.equals(c.folder),"Escaped titles and user-selected folder text are preserved.");
        check(round.tasks.get(0).notes.equals(t.notes)&&round.tasks.get(0).important&&round.tasks.get(0).completed,"Multiline notes and task flags are preserved.");
        check(xml.contains("day=\"0\"")&&xml.contains("end=\"24:00\""),"Export follows the existing desktop Sunday and time grammar.");
        invalid(()->WorkspaceTransfer.parse(null));invalid(()->WorkspaceTransfer.parse(""));invalid(()->WorkspaceTransfer.parse(xml.replace("version=\"1\"","version=\"2\"")));
        invalid(()->WorkspaceTransfer.parse(xml.replace("<Events>","<Events mystery=\"x\">")));
        invalid(()->WorkspaceTransfer.parse(xml.replace("<Courses>","<Events/><Courses>")));
        invalid(()->WorkspaceTransfer.parse(xml.replace("<Notes>","<Notes><Nested/>")));
        invalid(()->WorkspaceTransfer.parse(xml.replace("id=\"task-roundtrip\"","id=\"\"")));
        invalid(()->WorkspaceTransfer.parse(xml.replace("id=\"task-roundtrip\"","id=\"course-roundtrip\"")));
        invalid(()->WorkspaceTransfer.parse(xml.replace("high=\"true\"","high=\"yes\"")));
        invalid(()->WorkspaceTransfer.parse(xml.replace("day=\"0\"","day=\"7\"")));
        invalid(()->WorkspaceTransfer.parse(xml.replace("2026-01-05","2026-02-30")));
        invalid(()->WorkspaceTransfer.parse("<!DOCTYPE TriTimePlanner [<!ENTITY x SYSTEM 'file:///nonexistent'>]>"+xml));
        invalid(()->WorkspaceTransfer.parse("<!doctype TriTimePlanner>"+xml));
        invalid(()->WorkspaceTransfer.parse("x".repeat(WorkspaceTransfer.MAX_BYTES+1)));
        invalid(()->WorkspaceTransfer.parse("中".repeat(750000)));
    }
    public static void main(String[] args){
        check(PlannerData.BEIJING.getId().equals("Asia/Shanghai"),"Agenda grouping has a fixed Beijing time zone.");
        check(PlannerData.parseTime("8:30")==510&&PlannerData.parseTime("00:00")==0&&PlannerData.parseTime("24:00")==1440,"Valid times support start and end boundaries.");
        check(PlannerData.formatTime(0).equals("00:00")&&PlannerData.formatTime(1440).equals("24:00"),"Formatted times remain unambiguous.");
        for(String s:new String[]{null,"","24:01","23:60","-1:00","9:3","00:00:00","25:00"})invalid(()->PlannerData.parseTime(s));
        invalid(()->PlannerData.formatTime(-1));invalid(()->PlannerData.formatTime(1441));
        validation();recurrence();transfer();
        System.out.println("PASS: "+checks+" planner/recurrence/XML-boundary assertions.");
    }
}
