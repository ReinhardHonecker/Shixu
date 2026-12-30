package com.tritime.app;

import android.app.Activity;
import android.app.Instrumentation;
import android.app.NotificationManager;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProviderInfo;
import android.content.Context;
import android.content.ContextWrapper;
import android.content.Intent;
import android.content.SharedPreferences;
import android.database.DatabaseErrorHandler;
import android.database.sqlite.SQLiteDatabase;
import android.graphics.Rect;
import android.os.Build;
import android.os.Bundle;
import android.os.SystemClock;
import android.provider.Settings;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Chronometer;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.RemoteViews;
import android.widget.TextClock;
import android.widget.TextView;
import java.io.File;
import java.lang.reflect.Constructor;
import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.time.Instant;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/** Framework-only SQLite and RemoteViews checks using isolated storage and synthetic render data. */
public final class WorkspaceInstrumentation extends Instrumentation {
    private int checks;
    private Throwable failure;
    private boolean verifyUi;
    private boolean verifyController;
    private final StringBuilder report=new StringBuilder();
    private void check(boolean value,String message){if(!value)throw new AssertionError(message);checks++;}
    private void invalid(Runnable action){boolean failed=false;try{action.run();}catch(IllegalArgumentException expected){failed=true;}check(failed,"Invalid data must be rejected without partial writes.");}
    @Override public void onCreate(Bundle arguments){super.onCreate(arguments);verifyUi=arguments!=null&&"true".equals(arguments.getString("ui"));verifyController=arguments!=null&&"true".equals(arguments.getString("controller"));start();}
    @Override public void onStart(){
        try {
            verifyDatabase(getTargetContext());
            verifyCities(getTargetContext());
            runOnMainSync(()->{try{verifyWidgets(getTargetContext());}catch(Throwable error){failure=error;}});
            if(failure==null&&verifyController)verifyControllerBoundaries(getTargetContext());
            if(failure==null&&verifyUi)verifyActivity(getTargetContext());
        }catch(Throwable error){failure=error;}
        Bundle result=new Bundle();result.putInt("passed",checks);
        if(failure==null){result.putString("stream","\nPASS: "+checks+" workspace SQLite/RemoteViews/UI assertions\n"+report);finish(Activity.RESULT_OK,result);}
        else{result.putString("stream","\nFAIL after "+checks+" assertions: "+failure+"\n"+report);result.putString("failure",failure.toString());finish(Activity.RESULT_CANCELED,result);}
    }
    private static final class IsolatedContext extends ContextWrapper {
        private final File directory;
        private final String prefix="workspace_instrumentation_"+UUID.randomUUID()+"_";
        private final List<String> preferenceNames=new ArrayList<>();
        IsolatedContext(Context base){super(base);directory=new File(base.getCacheDir(),prefix);if(!directory.mkdir())throw new IllegalStateException("Cannot create isolated test directory");}
        @Override public Context getApplicationContext(){return this;}
        @Override public File getDatabasePath(String name){if(!new File(name).getName().equals(name))throw new IllegalArgumentException("Invalid database name");return new File(directory,name);}
        @Override public SQLiteDatabase openOrCreateDatabase(String name,int mode,SQLiteDatabase.CursorFactory factory){return SQLiteDatabase.openOrCreateDatabase(getDatabasePath(name),factory);}
        @Override public SQLiteDatabase openOrCreateDatabase(String name,int mode,SQLiteDatabase.CursorFactory factory,DatabaseErrorHandler handler){return SQLiteDatabase.openDatabase(getDatabasePath(name).getPath(),factory,SQLiteDatabase.CREATE_IF_NECESSARY,handler);}
        @Override public SharedPreferences getSharedPreferences(String name,int mode){String scoped=prefix+name;if(!preferenceNames.contains(scoped))preferenceNames.add(scoped);return super.getSharedPreferences(scoped,mode);}
        @Override public boolean deleteDatabase(String name){return SQLiteDatabase.deleteDatabase(getDatabasePath(name));}
        void cleanup(){deleteDatabase("workspace.db");directory.delete();for(String name:preferenceNames)if(name.startsWith(prefix))super.deleteSharedPreferences(name);}
    }
    private static PlannerData.Course course(String id){PlannerData.Course x=new PlannerData.Course();x.id=id;x.title="合成课程 "+id;x.location="合成地点";x.semesterStart=LocalDate.of(2026,1,5);x.weekday=1;x.firstWeek=1;x.lastWeek=4;return x;}
    private static PlannerData.Task task(String id){PlannerData.Task x=new PlannerData.Task();x.id=id;x.title="合成事项 "+id;x.date=LocalDate.of(2026,1,5);return x;}
    private void verifyDatabase(Context context){
        IsolatedContext isolated=new IsolatedContext(context);WorkspaceStore store=new WorkspaceStore(isolated);
        try {
            check(!isolated.getDatabasePath("workspace.db").equals(context.getDatabasePath("workspace.db")),"The test database cannot target the user's database.");
            check(store.getTasks().isEmpty()&&store.getCourses().isEmpty(),"An isolated first launch starts with an empty planner.");
            PlannerData.Task task=task("task-original");PlannerData.Course course=course("course-original");store.saveTask(task);store.saveCourse(course);
            check(store.agenda(LocalDate.of(2026,1,5)).size()==2,"SQLite courses and date-only tasks share the selected agenda.");
            task.completed=true;store.saveTask(task);check(store.getTasks().size()==1&&store.getTasks().get(0).completed,"Editing an existing ID updates rather than duplicating it.");
            PlannerData.Task detached=store.getTasks().get(0);detached.title="未保存修改";check(!store.getTasks().get(0).title.equals(detached.title),"Loaded records do not alias persisted data.");
            invalid(()->store.saveTask(task("course-original")));check(store.getCourses().size()==1&&store.getTasks().size()==1,"Cross-type ID collision leaves both tables intact.");
            PlannerData.Bundle incoming=new PlannerData.Bundle();incoming.tasks.add(task("task-new"));incoming.courses.add(course("course-new"));
            PlannerData.Task duplicate=PlannerData.copy(task);duplicate.id="duplicate-content";incoming.tasks.add(duplicate);
            String before=WorkspaceTransfer.toXml(store.exportData());check(store.previewMerge(incoming)==2,"Import preview counts only semantically new records.");
            check(WorkspaceTransfer.toXml(store.exportData()).equals(before),"Preview does not alter planner rows.");
            check(store.merge(incoming)==2&&store.getTasks().size()==2&&store.getCourses().size()==2,"Confirmed merge adds each new record once.");
            check(store.merge(incoming)==0,"Repeated import is idempotent by ID and content.");
            PlannerData.Bundle collisions=new PlannerData.Bundle();
            PlannerData.Task edited=PlannerData.copy(task);edited.notes="另一版本";collisions.tasks.add(edited);
            PlannerData.Course duplicateCourse=PlannerData.copy(course);duplicateCourse.folder="local";
            duplicateCourse.id="alias";collisions.courses.add(duplicateCourse);
            WorkspaceStore.MergeSummary plan=store.summary(collisions);
            check(plan.conflicts==1&&plan.duplicates==1&&plan.added==0,"Conflicts are disclosed separately from identical portable records.");
            check(store.merge(collisions)==0 && store.task(task.id).notes.isEmpty(),"Different content with same ID leaves the local record intact.");
            check(WorkspaceTransfer.parse(WorkspaceTransfer.portableXml(collisions)).courses.get(0).folder.isEmpty()
                && duplicateCourse.folder.equals("local"),"Portable export omits local folders without mutating the source.");
            check(store.markedDays(store.getCourses(),LocalDate.of(2026,1,5),42).size()==4,"Calendar dots use indexed tasks and recurrence.");
            check(store.nextRefresh(Instant.parse("2026-01-05T01:00:00Z")).equals(Instant.parse("2026-01-05T02:00:00Z")),"Course boundary before Beijing midnight.");
            check(store.agenda(LocalDate.of(2026,1,6)).isEmpty()&&store.course("missing")==null,"Date and ID queries are scoped.");
            PlannerData.Bundle broken=new PlannerData.Bundle();broken.tasks.add(task("same"));broken.courses.add(course("same"));
            invalid(()->store.merge(broken));check(store.getTasks().size()==2&&store.getCourses().size()==2,"A rejected import cannot leave a partial insertion.");
            PlannerData.Bundle round=WorkspaceTransfer.parse(WorkspaceTransfer.toXml(store.exportData()));check(round.tasks.size()==2&&round.courses.size()==2,"Actual SQLite export is accepted by the bounded desktop interchange parser.");
            store.deleteTask("task-original");check(store.getTasks().size()==1&&store.getCourses().size()==2,"Deleting a task leaves courses intact.");
            store.deleteCourse("course-original");check(store.getTasks().size()==1&&store.getCourses().size()==1,"Deleting a course leaves tasks intact.");
            store.close();try(WorkspaceStore reopened=new WorkspaceStore(isolated)){check(reopened.getTasks().size()==1&&reopened.getCourses().size()==1,"Records survive reopening the same isolated database.");}
            report.append("Isolated SQLite CRUD, preview/merge deduplication, rejection and reopen passed.\n");
        }finally{store.close();isolated.cleanup();}
    }
    private void verifyCities(Context context){
        ClockCity[] initial=TimeEngine.selection();
        IsolatedContext isolated=new IsolatedContext(context);
        try{
            ClockDirectory directory=CityPreferences.directory(isolated);
            CityPreferences.restore(isolated);
            check(TimeEngine.isDefault(),"No saved cities must start with the existing three");
            ClockCity[] changed=directory.decode("arbue|usnyc|npktm");
            CityPreferences.save(isolated,changed);
            TimeEngine.select(TimeEngine.defaults());
            CityPreferences.restore(isolated);
            check(TimeEngine.city(0).key.equals("arbue")&&TimeEngine.city(2).key.equals("npktm"),"Cold start reads the ordered selection");
            check(PlannerData.BEIJING.equals(TimeEngine.BEIJING)&&!TimeEngine.BEIJING.equals(TimeEngine.zone(0)),"Changing the main clock cannot change calendar grouping");
            isolated.getSharedPreferences("clock_cities",Context.MODE_PRIVATE).edit().putString("selected_v1","unknown|china|western").commit();
            CityPreferences.restore(isolated);
            check(TimeEngine.isDefault()&&!CityPreferences.warning().isEmpty(),"Missing time zones fall back with an explanation");
            CityPreferences.save(isolated,changed);
            check(CityPreferences.warning().isEmpty(),"Saving a valid choice clears the warning");
        }finally{isolated.cleanup();CityPreferences.restore(context);TimeEngine.select(initial);}
    }
    private void verifyWidgets(Context context)throws Exception{
        List<AppWidgetProviderInfo> providers=AppWidgetManager.getInstance(context).getInstalledProvidersForPackage(context.getPackageName(),null);
        check(providers.size()==8,"Four existing and four new provider identities must coexist.");
        for(int kind=0;kind<4;kind++) {
            AppWidgetProviderInfo found=null;for(AppWidgetProviderInfo info:providers)if(info.provider.equals(WorkspaceWidgetRenderer.provider(context,kind)))found=info;
            check(found!=null,"The new provider must be installed for kind "+kind);
            check(found.minWidth>0&&found.minHeight>0,"New providers declare fallback dimensions.");
            check(found.updatePeriodMillis==0||found.updatePeriodMillis>=1800000,"No provider requests a per-second or minute polling interval.");
            if(Build.VERSION.SDK_INT>=31)check(found.targetCellWidth==(kind==2?2:4)&&found.targetCellHeight==(kind==1?4:kind==3?1:2),"Grid hints must match the requested new component size.");
            if(kind<2)check(found.configure!=null&&found.configure.getClassName().equals(WorkspaceWidgetConfigActivity.class.getName()),"Each combined widget configures its own content.");
            else check(found.configure==null,"Standalone focus widgets do not require an irrelevant content mode picker.");
        }
        check(WorkspaceWidgetRenderer.kindForWidget(context,AppWidgetManager.INVALID_APPWIDGET_ID)==-1,"Invalid widget IDs are not accepted as configured instances.");
        invalid(()->WorkspaceWidgetRenderer.setMode(context,AppWidgetManager.INVALID_APPWIDGET_ID,1));
        for(int kind=0;kind<4;kind++)for(int mode=0;mode<2;mode++)for(boolean running:new boolean[]{false,true}) {
            if(kind>=2&&mode==0)continue;
            int[] heights=kind==0?new int[]{132,190}:kind==1?new int[]{340,400}:kind==3?new int[]{40,66,88}:new int[]{110,190};
            for(int height:heights)verifyWidgetAt(context,kind,mode,height,running);
        }
        ClockCity[] original=TimeEngine.selection();
        try{
            TimeEngine.select(CityPreferences.directory(context).decode("arbue|npktm|usnyc"));
            for(int kind=0;kind<2;kind++)for(int mode=0;mode<2;mode++)verifyWidgetAt(context,kind,mode,kind==0?190:340,false);
        }finally{TimeEngine.select(original);}
        for(int kind=0;kind<3;kind++)verifyReapply(context,kind);
        report.append("Workspace widget modes passed native apply, resize, mode changes and reapply.\n");
    }
    private void verifyReapply(Context context,int kind)throws Exception{
        Object data=syntheticData(true);
        Method render=WorkspaceWidgetRenderer.class.getDeclaredMethod("create",Context.class,int.class,int.class,int.class,Bundle.class,data.getClass());
        render.setAccessible(true);
        FrameLayout host=new FrameLayout(context);
        Bundle options=new Bundle();
        View root=null;
        for(int height:new int[]{132,400,132,400}){
            options.putInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT,height);
            RemoteViews views=(RemoteViews)render.invoke(null,context,kind,-1234,1,options,data);
            if(root==null){root=views.apply(context,host);host.addView(root);}
            else views.reapply(context,root);
            boolean small=height==132;
            for(String key:new String[]{"workspace_focus_hint","workspace_focus_detail","workspace_focus_progress"}){
                check(find(context,root,key).getVisibility()==(small?View.GONE:View.VISIBLE),"Repeated resize must restore "+key);
            }
            check(root.getPaddingTop()==dp(context,small?8:kind==2?11:kind==1?13:9),"Focus padding follows the latest bounds.");
            if(kind!=1)check((find(context,root,"workspace_content_heading").getVisibility()==View.VISIBLE)==(kind==0||!small),"Compact heading follows resize.");
            if(kind<2){
                ((RemoteViews)render.invoke(null,context,kind,-1234,0,options,data)).reapply(context,root);
                check(find(context,root,"workspace_focus_clock").getVisibility()==View.GONE,"No running clock on agenda.");
                check(root.getPaddingTop()==dp(context,kind==0?9:13),"Switching to agenda restores padding.");
            }
        }
        if(kind==0){
            Method hostRenderer=WorkspaceWidgetRenderer.class.getDeclaredMethod("forHost",Context.class,int.class,int.class,int.class,Bundle.class,data.getClass());
            hostRenderer.setAccessible(true);
            options.putInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT,110);
            options.putInt(AppWidgetManager.OPTION_APPWIDGET_MAX_HEIGHT,210);
            RemoteViews responsive=(RemoteViews)hostRenderer.invoke(null,context,kind,-1234,0,options,data);
            View current=responsive.apply(context,host);
            boolean landscape=context.getResources().getConfiguration().orientation==android.content.res.Configuration.ORIENTATION_LANDSCAPE;
            check(((LinearLayout)find(context,current,"workspace_agenda_content")).getChildCount()==(landscape?1:2),"Portrait must not inherit the smaller landscape row budget.");
            check((find(context,current,"workspace_content_heading").getVisibility()==View.VISIBLE)!=landscape,"Header adapts to the actual orientation.");
        }
    }
    private Object syntheticData(boolean running)throws Exception{
        Class<?> dataType=Class.forName("com.tritime.app.WorkspaceWidgetRenderer$Data");Constructor<?> constructor=dataType.getDeclaredConstructor();constructor.setAccessible(true);Object data=constructor.newInstance();
        List<PlannerData.Agenda> rows=new ArrayList<>();for(int i=0;i<7;i++){PlannerData.Agenda row=new PlannerData.Agenda();row.id="synthetic-"+i;row.title="合成安排 "+(i+1);row.location="测试地点";row.date=LocalDate.of(2026,1,5);row.startMinute=720+i*45;row.endMinute=row.startMinute+40;row.course=true;rows.add(row);}
        FocusEngine engine=new FocusEngine();long now=SystemClock.elapsedRealtime();if(running)engine.toggle(Math.max(0,now-60000));
        put(data,"today",LocalDate.of(2026,1,5));put(data,"now",Instant.parse("2026-01-05T04:00:00Z"));put(data,"agenda",rows);put(data,"focus",engine.snapshot(now));return data;
    }
    private static void put(Object object,String name,Object value)throws Exception{Field field=object.getClass().getDeclaredField(name);field.setAccessible(true);field.set(object,value);}
    private void verifyWidgetAt(Context context,int kind,int mode,int heightDp,boolean running)throws Exception{
        Object data=syntheticData(running);Method create=WorkspaceWidgetRenderer.class.getDeclaredMethod("create",Context.class,int.class,int.class,int.class,Bundle.class,data.getClass());create.setAccessible(true);
        Bundle options=new Bundle();options.putInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT,heightDp);
        RemoteViews remote=(RemoteViews)create.invoke(null,context,kind,-1234,mode,options,data);FrameLayout host=new FrameLayout(context);View widget=remote.apply(context,host);host.addView(widget,new FrameLayout.LayoutParams(-1,-1));
        int width=dp(context,kind==2?176:300),height=dp(context,heightDp);host.measure(View.MeasureSpec.makeMeasureSpec(width,View.MeasureSpec.EXACTLY),View.MeasureSpec.makeMeasureSpec(height,View.MeasureSpec.EXACTLY));host.layout(0,0,width,height);
        check(widget.getWidth()==width&&widget.getHeight()==height,"RemoteViews fill the exact allocated bounds.");
        if(kind<2)for(int zone=0;zone<3;zone++){String name=new String[]{"workspace_clock_china","workspace_clock_finland","workspace_clock_west"}[zone];View view=find(context,widget,name);check(view instanceof TextClock,"Combined clocks use native TextClock.");check(TimeEngine.city(zone).launcherZone(Instant.parse("2026-01-05T04:00:00Z")).equals(((TextClock)view).getTimeZone()),"Each native clock keeps its selected world time zone.");}
        if(kind<2)for(int zone=0;zone<3;zone++){
            TextClock label=(TextClock)find(context,widget,new String[]{"workspace_city_china","workspace_city_finland","workspace_city_west"}[zone]);
            String expected=TimeEngine.isDefault()&&zone==2?"美西":TimeEngine.city(zone).shortName;
            check(label.getText().toString().startsWith(expected+" "),"The clock header uses the current city and its local date");
            check(label.getTimeZone().equals(TimeEngine.city(zone).launcherZone(Instant.parse("2026-01-05T04:00:00Z"))),"Header date zone follows selected city");
            check(label.getLayout()!=null&&label.getLayout().getEllipsisCount(0)==0,"Combined header leaves room for the date");
        }
        boolean focus=kind>=2||mode==1;
        if(focus){View chronometer=find(context,widget,"workspace_focus_clock"),value=find(context,widget,"workspace_focus_value"),toggle=find(context,widget,"workspace_focus_toggle");check(chronometer instanceof Chronometer&&!((Chronometer)chronometer).isCountDown(),"The native running display counts positive elapsed time without a negative overdue countdown.");check((chronometer.getVisibility()==View.VISIBLE)==running&&(value.getVisibility()==View.VISIBLE)!=running,"Idle/running states select a single timer display.");check(toggle instanceof TextView&&!((TextView)toggle).getText().toString().isEmpty(),"Each focus widget has one labelled start/pause main control.");assertWithin(widget,toggle,width,height);assertWithin(widget,running?chronometer:value,width,height);}
        else{LinearLayout agenda=(LinearLayout)find(context,widget,"workspace_agenda_content");check(agenda.getChildCount()>=1&&agenda.getChildCount()<=(kind==0?2:5),"Agenda capacity is bounded for its widget size.");if(kind==0&&heightDp==132)check(agenda.getChildCount()==1,"Short compact allocations drop to a single readable agenda row.");for(int i=0;i<agenda.getChildCount();i++)assertWithin(widget,agenda.getChildAt(i),width,height);}
    }
    private static int dp(Context context,int value){return Math.round(value*context.getResources().getDisplayMetrics().density);}
    private void verifyControllerBoundaries(Context context)throws Exception{
        // These tests deliberately exercise Android's real alarm identity. They can
        // only run in an explicitly requested disposable emulator, never a phone.
        if(!((Build.HARDWARE.equals("ranchu")||Build.HARDWARE.equals("goldfish"))&&Build.PRODUCT.startsWith("sdk_")))throw new IllegalStateException("Controller boundary checks are restricted to the disposable SDK emulator.");
        AppWidgetManager manager=AppWidgetManager.getInstance(context);for(int kind=0;kind<4;kind++)if(manager.getAppWidgetIds(WorkspaceWidgetRenderer.provider(context,kind)).length!=0)throw new IllegalStateException("Controller checks require no bound new widgets.");
        IsolatedContext isolated=new IsolatedContext(context);Constructor<FocusController> create=FocusController.class.getDeclaredConstructor(Context.class);create.setAccessible(true);FocusController controller=null;
        try{
            if(Build.VERSION.SDK_INT>=31){
                String grantAction=android.app.AlarmManager.ACTION_SCHEDULE_EXACT_ALARM_PERMISSION_STATE_CHANGED;
                boolean declared=false;
                for(android.content.pm.ResolveInfo receiver:context.getPackageManager().queryBroadcastReceivers(
                        new Intent(grantAction).setPackage(context.getPackageName()),0)){
                    if(FocusAlarmReceiver.class.getName().equals(receiver.activityInfo.name)){
                        declared=true;
                        check(!receiver.activityInfo.exported,"Only the system or this app can reach the grant receiver.");
                    }
                }
                check(declared,"The actual package must register the exact-alarm grant action.");
            }
            controller=create.newInstance(isolated);Field engineField=FocusController.class.getDeclaredField("engine");engineField.setAccessible(true);FocusEngine engine=(FocusEngine)engineField.get(controller);
            long now=SystemClock.elapsedRealtime();check(now>61000,"The emulator must have enough uptime for a synthetic elapsed stage.");
            engine.configure("合成阶段边界",3,1,1);engine.toggle(now-60001);put(controller,"lastStage",0);put(controller,"lastStatus",FocusEngine.RUNNING);
            SharedPreferences prefs=isolated.getSharedPreferences("workspace_focus",Context.MODE_PRIVATE);prefs.edit().putBoolean("enhanced",false).commit();
            FocusEngine.Snapshot current=controller.snapshot();check(current.stageIndex==1&&current.running,"A widget-style snapshot can discover a stage boundary before the alarm callback.");
            check(prefs.getInt("index",-1)==1&&prefs.getInt("status",-1)==FocusEngine.RUNNING,"The newly discovered boundary is persisted immediately.");
            check(!(Boolean)get(controller,"pendingNotice"),"Snapshot consumes the boundary notice even with reminders disabled.");
            controller.snapshot();check(!(Boolean)get(controller,"pendingNotice"),"Repeated same-stage snapshots cannot queue the old boundary again.");
            int boot=Settings.Global.getInt(context.getContentResolver(),Settings.Global.BOOT_COUNT,-1);now=SystemClock.elapsedRealtime();
            prefs.edit().putString("name","合成恢复边界").putString("sequence","W1,B1,W1").putInt("status",FocusEngine.RUNNING).putInt("index",0).putLong("remaining",1000).putLong("anchor",now-2000).putInt("boot",boot).putBoolean("enhanced",true).commit();
            controller=create.newInstance(isolated);check((Boolean)get(controller,"pendingNotice"),"A restored checkpoint records an unconsumed crossed-stage notice.");
            current=controller.snapshot();check(current.stageIndex==1&&prefs.getInt("index",-1)==1,"Restore-discovered boundaries are persisted before their notice is consumed.");
            check(!(Boolean)get(controller,"pendingNotice"),"Snapshot consumes a restored boundary, including notification-permission denial.");
            controller=create.newInstance(isolated);check(!(Boolean)get(controller,"pendingNotice"),"Recreating the process model after consumption cannot replay that old alert.");
            controller.reset();
            controller.boundaryDelivered();
            check(!controller.snapshot().running,"An old boundary after reset must not restart a timer.");
            controller.toggle();
            long before=controller.snapshot().endElapsedRealtime;
            controller.boundaryDelivered();
            controller.refresh();controller.refresh();
            check(controller.snapshot().endElapsedRealtime==before,"Reentering or rechecking must never restart the stage.");
            controller.toggle();
            controller.boundaryDelivered();
            check(controller.snapshot().status==FocusEngine.PAUSED,"An old boundary cannot resume a paused timer.");
            controller.reset();
            verifyProtectedFocus(isolated,create,prefs,boot);
            report.append("Emulator-only focus-controller snapshot/restore boundary persistence and no-replay checks passed; this does not assert Doze alarm delivery timing.\n");
        }finally{if(controller!=null&&!controller.needsRecovery())controller.reset();NotificationManager notifications=(NotificationManager)context.getSystemService(Context.NOTIFICATION_SERVICE);if(notifications!=null)notifications.cancel(7602);isolated.cleanup();}
    }
    private void expectStorageError(Runnable action){
        try{action.run();}catch(IllegalStateException expected){
            check(expected.getMessage()!=null&&!expected.getMessage().isEmpty(),"A refused action must explain why.");
            return;
        }
        throw new AssertionError("Protected/failed focus writes must not report success.");
    }
    // The isolated preference store is real. Simulate a failed disk flush after
    // the in-process preference map changed, including chained Editor calls.
    private static final class FailingFocusContext extends ContextWrapper {
        boolean failNext;
        FailingFocusContext(IsolatedContext base){super(base);}
        @Override public Context getApplicationContext(){return this;}
        @Override public SharedPreferences getSharedPreferences(String name,int mode){
            SharedPreferences base=super.getSharedPreferences(name,mode);
            if(!"workspace_focus".equals(name))return base;
            ClassLoader loader=WorkspaceInstrumentation.class.getClassLoader();
            return (SharedPreferences)java.lang.reflect.Proxy.newProxyInstance(loader,new Class<?>[]{SharedPreferences.class},
                (proxy,method,args)->{
                    if(!method.getName().equals("edit")){
                        try{return method.invoke(base,args);}
                        catch(java.lang.reflect.InvocationTargetException wrapped){throw wrapped.getCause();}
                    }
                    SharedPreferences.Editor editor=base.edit();
                    return java.lang.reflect.Proxy.newProxyInstance(loader,new Class<?>[]{SharedPreferences.Editor.class},
                        (wrapper,operation,values)->{
                            Object result=operation.invoke(editor,values);
                            if(operation.getName().equals("commit")&&failNext){failNext=false;return false;}
                            return result==editor?wrapper:result;
                        });
                });
        }
    }
    private void verifyProtectedFocus(IsolatedContext isolated,Constructor<FocusController> create,SharedPreferences prefs,int boot)throws Exception{
        check(prefs.edit().clear().putBoolean("enhanced",false).commit(),"Initialize an isolated preferences file.");
        FocusController fresh=create.newInstance(isolated);
        check(!fresh.needsRecovery()&&fresh.warning().isEmpty(),"Reminder-only preferences must not invalidate a fresh timer.");
        fresh.setPlan("合成计划",5,2,1);
        check(prefs.edit().putString("sequence","BAD").commit(),"Prepare a damaged sequence.");
        java.util.Map<String,?> original=prefs.getAll();
        FailingFocusContext storage=new FailingFocusContext(isolated);
        FocusController protectedTimer=create.newInstance(storage);
        check(protectedTimer.needsRecovery()&&!protectedTimer.warning().isEmpty(),"Damaged sequences are explicitly protected.");
        check(protectedTimer.snapshot().status==FocusEngine.IDLE,"Recovery preview must not run a timer.");
        expectStorageError(protectedTimer::toggle);
        expectStorageError(protectedTimer::skip);
        expectStorageError(protectedTimer::reset);
        protectedTimer.refresh();
        invalid(()->protectedTimer.setPlan("",1,1,0));
        check(original.equals(prefs.getAll())&&create.newInstance(isolated).needsRecovery(),"Ordinary actions and invalid plans cannot replace a damaged record.");
        storage.failNext=true;
        expectStorageError(()->protectedTimer.setPlan("失败的替代",6,2,1));
        check(original.equals(prefs.getAll())&&protectedTimer.needsRecovery(),"An unsuccessful repair preserves the damaged fields.");
        protectedTimer.setPlan("新计划",6,2,1);
        check(!protectedTimer.needsRecovery()&&protectedTimer.warning().isEmpty(),"Confirmed, committed replacement unlocks normal controls.");
        check(create.newInstance(isolated).snapshot().name.equals("新计划"),"A confirmed replacement survives a restart.");
        check(prefs.edit().remove("sequence").commit()&&create.newInstance(isolated).needsRecovery(),"Partial checkpoints cannot silently become fresh plans.");
        check(prefs.edit().putString("sequence","W2,B1,W2,B1").putString("remaining","not a number").commit()
            &&create.newInstance(isolated).needsRecovery(),"A value of the wrong type is protected as well.");
        check(prefs.edit().putLong("remaining",45000L).putInt("status",FocusEngine.RUNNING).putInt("boot",boot-1)
            .putLong("anchor",SystemClock.elapsedRealtime()-1000).commit(),"Prepare an earlier boot checkpoint.");
        FocusController paused=create.newInstance(storage);
        FocusEngine.Snapshot afterBoot=paused.snapshot();
        check(afterBoot.status==FocusEngine.PAUSED&&afterBoot.remainingMillis==45000L&&prefs.getInt("status",-1)==FocusEngine.PAUSED,
            "Boot mismatch is durably paused before any timer action.");
        original=prefs.getAll();
        storage.failNext=true;expectStorageError(paused::toggle);
        check(!paused.snapshot().running&&!paused.warning().isEmpty()&&original.equals(prefs.getAll()),"A failed resume never becomes active.");
        storage.failNext=true;expectStorageError(()->paused.setEnhancedReminder(true));
        check(!paused.enhancedReminderEnabled()&&original.equals(prefs.getAll()),"The old reminder choice survives a failed commit.");
        storage.failNext=true;expectStorageError(()->paused.setPlan("未保存计划",3,1,1));
        check(original.equals(prefs.getAll())&&paused.snapshot().name.equals("新计划"),"An unsuccessful plan update preserves the live plan and the saved checkpoint.");
        paused.setEnhancedReminder(false);
        paused.toggle();
        check(paused.snapshot().running&&paused.warning().isEmpty(),"A successful retry clears the write warning.");
        storage.failNext=true;expectStorageError(paused::toggle);
        check(paused.snapshot().running&&prefs.getInt("status",-1)==FocusEngine.RUNNING,"A failed pause keeps the existing timer running.");
        paused.reset();
        long now=SystemClock.elapsedRealtime();
        FocusEngine engine=(FocusEngine)get(paused,"engine");
        engine.configure("合成单段",1,1,0);engine.toggle(now-60001);put(paused,"lastStatus",FocusEngine.RUNNING);
        storage.failNext=true;
        check(paused.snapshot().status==FocusEngine.COMPLETED&&!paused.warning().isEmpty(),"An automatic save failure cannot interrupt a completed timer.");
        put(paused,"lastSave",now-16000);
        check(paused.snapshot().status==FocusEngine.COMPLETED&&paused.warning().isEmpty()
            &&create.newInstance(isolated).snapshot().status==FocusEngine.COMPLETED,"The completed checkpoint retries without starting a new session.");
        report.append("Protected focus records, failed commits, explicit repairs and reboot pausing verified with isolated preferences.\n");
    }
    private static Object get(Object object,String name)throws Exception{Field field=object.getClass().getDeclaredField(name);field.setAccessible(true);return field.get(object);}
    private View find(Context context,View root,String name){int id=context.getResources().getIdentifier(name,"id",context.getPackageName());check(id!=0,"Required resource ID exists: "+name);View view=root.findViewById(id);check(view!=null,"The inflated widget contains: "+name);return view;}
    private void assertWithin(View root,View child,int width,int height){int x=0,y=0;View current=child;while(current!=root){x+=current.getLeft();y+=current.getTop();if(!(current.getParent() instanceof View))throw new AssertionError("Detached child");current=(View)current.getParent();}check(child.getWidth()>0&&child.getHeight()>0&&x>=0&&y>=0&&x+child.getWidth()<=width&&y+child.getHeight()<=height,"Primary widget content must remain inside its allocated bounds.");}
    private static String allText(View view){StringBuilder out=new StringBuilder();if(view instanceof TextView)out.append(((TextView)view).getText()).append('\n');if(view instanceof ViewGroup)for(int i=0;i<((ViewGroup)view).getChildCount();i++)out.append(allText(((ViewGroup)view).getChildAt(i)));return out.toString();}
    private void verifyActivity(Context context){
        WorkspaceActivity activity=(WorkspaceActivity)startActivitySync(new Intent(context,WorkspaceActivity.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK).putExtra("page","today"));waitForIdleSync();
        try{
            runOnMainSync(()->{
                activity.onNewIntent(new Intent(context,WorkspaceActivity.class).putExtra("page","calendar").putExtra("date","2000-02-29"));
                activity.onNewIntent(new Intent(context,WorkspaceActivity.class).putExtra("page","today"));
                try{check(get(activity,"selected").equals(LocalDate.now(PlannerData.BEIJING)),"Widget opens today's actual Beijing date, not its last render date.");}
                catch(Exception exception){throw new AssertionError(exception);}
            });
            for(String page:new String[]{"today","calendar","focus"}){runOnMainSync(()->{activity.onNewIntent(new Intent(context,WorkspaceActivity.class).putExtra("page",page));String text=allText(activity.getWindow().getDecorView());check(text.contains("今日")&&text.contains("日历")&&text.contains("专注")&&text.contains("换算"),"The workspace keeps all four top-level navigation entries.");check(activity.getWindow().getDecorView().getWidth()>0,"The selected native page lays out successfully: "+page);});waitForIdleSync();}
            runOnMainSync(()->{
                try{
                    View button=(View)get(activity,"focusToggle");
                    android.graphics.Rect visible=new android.graphics.Rect();
                    check(button.getLocalVisibleRect(visible) && visible.height()>=button.getHeight()-1,"Focus controls fully visible before scrolling.");
                }catch(Exception ex){throw new AssertionError(ex);}
            });
            report.append("Native today/calendar/focus pages launched and changed successfully on request.\n");
        }finally{runOnMainSync(activity::finish);}
    }
}
