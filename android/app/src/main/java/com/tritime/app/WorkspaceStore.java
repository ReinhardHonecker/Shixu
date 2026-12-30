package com.tritime.app;

import android.content.ContentValues;
import android.content.Context;
import android.database.Cursor;
import android.database.sqlite.SQLiteDatabase;
import android.database.sqlite.SQLiteOpenHelper;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

/** App-private transactional storage. No legacy path discovery or network reads. */
public final class WorkspaceStore extends SQLiteOpenHelper {
    public WorkspaceStore(Context context){super(context.getApplicationContext(),"workspace.db",null,1);}
    @Override public void onCreate(SQLiteDatabase db){
        db.execSQL("CREATE TABLE tasks(id TEXT PRIMARY KEY,title TEXT NOT NULL,day TEXT NOT NULL,notes TEXT NOT NULL,important INTEGER NOT NULL,completed INTEGER NOT NULL)");
        db.execSQL("CREATE INDEX tasks_day ON tasks(day)");
        db.execSQL("CREATE TABLE courses(id TEXT PRIMARY KEY,title TEXT NOT NULL,location TEXT NOT NULL,folder TEXT NOT NULL,weekday INTEGER NOT NULL,startMinute INTEGER NOT NULL,endMinute INTEGER NOT NULL,semester TEXT NOT NULL,firstWeek INTEGER NOT NULL,lastWeek INTEGER NOT NULL,pattern INTEGER NOT NULL)");
    }
    @Override public void onUpgrade(SQLiteDatabase db,int oldVersion,int newVersion){throw new IllegalStateException("不支持的日程数据库版本");}
    public List<PlannerData.Task> getTasks(){return tasks(null,null);}
    private List<PlannerData.Task> tasks(String where,String[] args){
        List<PlannerData.Task> list=new ArrayList<>();
        try(Cursor c=getReadableDatabase().query("tasks",null,where,args,null,null,"day,title,id")){
            while(c.moveToNext()){
                PlannerData.Task x=new PlannerData.Task();
                x.id=s(c,"id");x.title=s(c,"title");x.date=LocalDate.parse(s(c,"day"));x.notes=s(c,"notes");
                x.important=i(c,"important")!=0;x.completed=i(c,"completed")!=0;list.add(x);
            }
        }
        return list;
    }
    public List<PlannerData.Course> getCourses(){return courses(null,null);}
    private List<PlannerData.Course> courses(String where,String[] args){
        List<PlannerData.Course> list=new ArrayList<>();
        try(Cursor c=getReadableDatabase().query("courses",null,where,args,null,null,"weekday,startMinute,title,id")){
            while(c.moveToNext()){
                PlannerData.Course x=new PlannerData.Course();
                x.id=s(c,"id");x.title=s(c,"title");x.location=s(c,"location");x.folder=s(c,"folder");
                x.weekday=i(c,"weekday");x.startMinute=i(c,"startMinute");x.endMinute=i(c,"endMinute");
                x.semesterStart=LocalDate.parse(s(c,"semester"));x.firstWeek=i(c,"firstWeek");
                x.lastWeek=i(c,"lastWeek");x.weekPattern=i(c,"pattern");list.add(x);
            }
        }
        return list;
    }
    PlannerData.Task task(String id){List<PlannerData.Task> rows=tasks("id=?",new String[]{id});return rows.isEmpty()?null:rows.get(0);}
    PlannerData.Course course(String id){List<PlannerData.Course> rows=courses("id=?",new String[]{id});return rows.isEmpty()?null:rows.get(0);}
    private List<PlannerData.Course> coursesForDay(LocalDate date){
        return courses("weekday=? AND semester<=? AND semester>?",new String[]{
            Integer.toString(date.getDayOfWeek().getValue()),date.toString(),date.minusWeeks(60).toString()});
    }
    public List<PlannerData.Agenda> agenda(LocalDate date){
        return PlannerData.agenda(coursesForDay(date),tasks("day=?",new String[]{date.toString()}),date);
    }
    java.time.Instant nextRefresh(java.time.Instant now){
        LocalDate date=now.atZone(PlannerData.BEIJING).toLocalDate();
        return PlannerData.nextRefresh(now,PlannerData.agenda(coursesForDay(date),java.util.Collections.emptyList(),date));
    }
    Set<LocalDate> markedDays(List<PlannerData.Course> rules,LocalDate first,int days){
        Set<LocalDate> marked=PlannerData.markedDays(rules,java.util.Collections.emptyList(),first,days);
        try(Cursor c=getReadableDatabase().rawQuery("SELECT DISTINCT day FROM tasks WHERE day>=? AND day<?",
                new String[]{first.toString(),first.plusDays(days).toString()})){
            while(c.moveToNext())marked.add(LocalDate.parse(c.getString(0)));
        }
        return marked;
    }
    public void saveTask(PlannerData.Task task){PlannerData.validate(task);SQLiteDatabase db=getWritableDatabase();db.beginTransaction();try{if(exists(db,"courses",task.id))throw new IllegalArgumentException("记录ID已被课程使用");if(!exists(db,"tasks",task.id)&&count(db,"tasks")>=5000)throw new IllegalArgumentException("事项数量过多");if(db.insertWithOnConflict("tasks",null,values(task),SQLiteDatabase.CONFLICT_REPLACE)<0)throw new IllegalStateException("事项保存失败");db.setTransactionSuccessful();}finally{db.endTransaction();}}
    public void saveCourse(PlannerData.Course course){PlannerData.validate(course);SQLiteDatabase db=getWritableDatabase();db.beginTransaction();try{if(exists(db,"tasks",course.id))throw new IllegalArgumentException("记录ID已被事项使用");if(!exists(db,"courses",course.id)&&count(db,"courses")>=2000)throw new IllegalArgumentException("课程数量过多");if(db.insertWithOnConflict("courses",null,values(course),SQLiteDatabase.CONFLICT_REPLACE)<0)throw new IllegalStateException("课程保存失败");db.setTransactionSuccessful();}finally{db.endTransaction();}}
    public void deleteTask(String id){getWritableDatabase().delete("tasks","id=?",new String[]{id});}
    public void deleteCourse(String id){getWritableDatabase().delete("courses","id=?",new String[]{id});}
    public PlannerData.Bundle exportData(){PlannerData.Bundle data=new PlannerData.Bundle();data.tasks.addAll(getTasks());data.courses.addAll(getCourses());return data;}
    static final class MergeSummary {
        int added,duplicates,conflicts;
        final List<String> titles=new ArrayList<>();
        boolean accept(java.util.Map<String,String> ids,Set<String> seen,String id,String content,String title){
            if(ids.containsKey(id)&&!content.equals(ids.get(id))){conflicts++;return false;}
            if(!seen.add(content)){duplicates++;return false;}
            if(titles.size()<6)titles.add(title);
            added++;return true;
        }
    }
    public int previewMerge(PlannerData.Bundle incoming){return summary(incoming).added;}
    MergeSummary summary(PlannerData.Bundle incoming){return mergeInternal(incoming,false);}
    public int merge(PlannerData.Bundle incoming){return mergeInternal(incoming,true).added;}
    private MergeSummary mergeInternal(PlannerData.Bundle incoming,boolean write){
        PlannerData.validate(incoming);
        SQLiteDatabase db=getWritableDatabase();db.beginTransaction();
        try{
            PlannerData.Bundle current=exportData();
            java.util.Map<String,String> ids=new java.util.HashMap<>();
            Set<String> seen=new HashSet<>();
            for(PlannerData.Task x:current.tasks){String key=PlannerData.taskKey(x);ids.put(x.id,key);seen.add(key);}
            for(PlannerData.Course x:current.courses){String key=PlannerData.courseKey(x);ids.put(x.id,key);seen.add(key);}
            MergeSummary result=new MergeSummary();
            int tasks=current.tasks.size(),courses=current.courses.size();
            for(PlannerData.Task x:incoming.tasks){
                if(!result.accept(ids,seen,x.id,PlannerData.taskKey(x),x.title))continue;
                if(++tasks>5000)throw new IllegalArgumentException("合并后事项数量过多");
                if(write)db.insertOrThrow("tasks",null,values(x));
            }
            for(PlannerData.Course x:incoming.courses){
                if(!result.accept(ids,seen,x.id,PlannerData.courseKey(x),x.title))continue;
                if(++courses>2000)throw new IllegalArgumentException("合并后课程数量过多");
                if(write)db.insertOrThrow("courses",null,values(x));
            }
            db.setTransactionSuccessful();return result;
        }finally{db.endTransaction();}
    }
    private static String s(Cursor c,String name){return c.getString(c.getColumnIndexOrThrow(name));}
    private static int i(Cursor c,String name){return c.getInt(c.getColumnIndexOrThrow(name));}
    private static boolean exists(SQLiteDatabase db,String table,String id){try(Cursor c=db.query(table,new String[]{"id"},"id=?",new String[]{id},null,null,null)){return c.moveToFirst();}}
    private static long count(SQLiteDatabase db,String table){try(Cursor c=db.rawQuery("SELECT COUNT(*) FROM "+table,null)){c.moveToFirst();return c.getLong(0);}}
    private static ContentValues values(PlannerData.Task x){ContentValues v=new ContentValues();v.put("id",x.id);v.put("title",x.title);v.put("day",x.date.toString());v.put("notes",x.notes);v.put("important",x.important?1:0);v.put("completed",x.completed?1:0);return v;}
    private static ContentValues values(PlannerData.Course x){ContentValues v=new ContentValues();v.put("id",x.id);v.put("title",x.title);v.put("location",x.location);v.put("folder",x.folder);v.put("weekday",x.weekday);v.put("startMinute",x.startMinute);v.put("endMinute",x.endMinute);v.put("semester",x.semesterStart.toString());v.put("firstWeek",x.firstWeek);v.put("lastWeek",x.lastWeek);v.put("pattern",x.weekPattern);return v;}
}
