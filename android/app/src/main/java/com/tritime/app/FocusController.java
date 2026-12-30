package com.tritime.app;

import android.Manifest;
import android.app.AlarmManager;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.os.Build;
import android.os.SystemClock;
import android.provider.Settings;
import java.util.Map;
import java.util.Set;

/** One durable focus session. Scheduling happens at boundaries, never once per second. */
public final class FocusController {
    public static final String ACTION_BOUNDARY="com.tritime.app.FOCUS_BOUNDARY";
    private static FocusController instance;
    public static synchronized FocusController get(Context context){if(instance==null)instance=new FocusController(context.getApplicationContext());return instance;}
    private final Context context;
    private final SharedPreferences prefs;
    private FocusEngine engine=new FocusEngine();
    private final AlarmManager alarms;
    private final FocusSchedule registration=new FocusSchedule();
    private String alarmWarning="";
    private static final String CHANNEL_ID="workspace_focus_stages";
    private int bootCount,lastStage,lastStatus;
    private long lastSave;
    private boolean pendingNotice;
    private static final String[] STATE_KEYS={"name","sequence","status","index","remaining","anchor","boot"};
    private static final String[] REMINDER_KEYS={"enhanced"};
    private static final String RECOVERY="专注存档损坏，当前仅显示默认计划。请在「专注」中编辑并确认保存新计划。";
    private boolean protectedState,retryCheckpoint,enhanced;
    private String saveWarning="",reminderWarning="";
    private FocusController(Context context){
        this.context=context;prefs=context.getSharedPreferences("workspace_focus",Context.MODE_PRIVATE);alarms=(AlarmManager)context.getSystemService(Context.ALARM_SERVICE);
        bootCount=Settings.Global.getInt(context.getContentResolver(),Settings.Global.BOOT_COUNT,-1);long now=SystemClock.elapsedRealtime();
        try{enhanced=prefs.getBoolean("enhanced",false);}
        catch(ClassCastException error){reminderWarning="提醒设置无效，请重新设置本地提醒。";}
        try{
            // Versions 3.0 and 3.1 always wrote all seven fields together.
            // Reminder-only preferences are legitimate on a fresh installation.
            int present=0;
            for(String key:STATE_KEYS)if(prefs.contains(key))present++;
            if(present!=0){
                if(present!=STATE_KEYS.length)throw new IllegalArgumentException("专注存档缺少字段");
                FocusEngine.State saved=new FocusEngine.State();
                saved.name=prefs.getString("name",null);
                saved.sequence=prefs.getString("sequence",null);
                saved.status=prefs.getInt("status",-1);
                saved.stageIndex=prefs.getInt("index",-1);
                saved.remainingMillis=prefs.getLong("remaining",-1);
                saved.anchorElapsed=prefs.getLong("anchor",-1);
                saved.bootCount=prefs.getInt("boot",-1);
                engine.restore(saved,now,bootCount);
                FocusEngine.Snapshot restored=engine.snapshot(now);
                pendingNotice=saved.status==FocusEngine.RUNNING&&(saved.stageIndex!=restored.stageIndex||restored.status==FocusEngine.COMPLETED);
                // Persist a reboot/clock-regression pause before a subsequent process
                // can mistake the old running anchor for a still-valid session.
                if(saved.status==FocusEngine.RUNNING&&restored.status==FocusEngine.PAUSED)autoSave(now,true);
            }
        }catch(IllegalArgumentException|ClassCastException error){protectedState=true;}
        FocusEngine.Snapshot current=engine.snapshot(now);lastStage=current.stageIndex;lastStatus=current.status;lastSave=now;
        // A restored running session needs its existing boundary re-armed after
        // process recreation or an application update, without a polling service.
        schedule(current);
    }
    public synchronized FocusEngine.Snapshot snapshot(){
        long now=SystemClock.elapsedRealtime();FocusEngine.Snapshot current=engine.snapshot(now);
        boolean changed=current.stageIndex!=lastStage||current.status!=lastStatus;
        if(changed){
            if(lastStatus==FocusEngine.RUNNING)pendingNotice=true;
            autoSave(now,true);
            schedule(current);
        }else if(pendingNotice)autoSave(now,true);
        else if((current.running||retryCheckpoint)&&now-lastSave>=15000)autoSave(now,retryCheckpoint);
        lastStage=current.stageIndex;lastStatus=current.status;
        // A widget update may observe a boundary before its alarm is delivered.
        // Consume here as well as from refresh, so replacing that stale alarm
        // cannot postpone the reminder until a later phase. Permission denial
        // deliberately consumes the notice rather than replaying old alerts.
        boolean notify=pendingNotice&&enhancedReminderEnabled();pendingNotice=false;
        if(notify)notifyStage(current);
        return current;
    }
    public synchronized boolean needsRecovery(){return protectedState;}
    private FocusEngine beginAction(){
        if(protectedState)throw new IllegalStateException(RECOVERY);
        return engine.copyForAction();
    }
    public synchronized void toggle(){
        FocusEngine next=beginAction();long now=SystemClock.elapsedRealtime();
        next.toggle(now);commitAction(next,now);
    }
    public synchronized void skip(){
        FocusEngine next=beginAction();long now=SystemClock.elapsedRealtime();
        next.skip(now);commitAction(next,now);
    }
    public synchronized void reset(){
        FocusEngine next=beginAction();long now=SystemClock.elapsedRealtime();
        next.reset(now);commitAction(next,now);
    }
    /** Caller confirms replacement first when needsRecovery() is true. */
    public synchronized void setPlan(String name,int totalMinutes,int workMinutes,int restMinutes){
        FocusEngine candidate=new FocusEngine();
        candidate.configure(name,totalMinutes,workMinutes,restMinutes);
        commitAction(candidate,SystemClock.elapsedRealtime());
    }
    public synchronized void refresh(){FocusEngine.Snapshot current=snapshot();schedule(current);WorkspaceWidgetRenderer.updateAll(context);}
    synchronized void boundaryDelivered(){
        // One-shot delivery consumes the alarm. A delayed callback must never
        // restart a paused session or replay a previously consumed stage.
        registration.delivered(SystemClock.elapsedRealtime());
        refresh();
    }
    public synchronized void setEnhancedReminder(boolean enabled){
        try{commitOrRestore(prefs.edit().putBoolean("enhanced",enabled),REMINDER_KEYS,"无法保存提醒设置，请检查存储空间。");}
        catch(IllegalStateException error){reminderWarning=error.getMessage();throw error;}
        enhanced=enabled;reminderWarning="";
        schedule(snapshot());WorkspaceWidgetRenderer.updateAll(context);
    }
    public synchronized boolean enhancedReminderEnabled(){return enhanced;}
    public boolean canScheduleExact(){return Build.VERSION.SDK_INT<31||alarms.canScheduleExactAlarms();}
    boolean notificationsEnabled(){
        if(Build.VERSION.SDK_INT>=33&&context.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED)return false;
        NotificationManager manager=context.getSystemService(NotificationManager.class);
        if(manager==null||!manager.areNotificationsEnabled())return false;
        NotificationChannel channel=manager.getNotificationChannel(CHANNEL_ID);
        return channel==null||channel.getImportance()!=NotificationManager.IMPORTANCE_NONE;
    }
    public synchronized String warning(){
        return ((protectedState?RECOVERY+" ":"")+saveWarning+" "+reminderWarning+" "+alarmWarning).trim();
    }
    private void commitAction(FocusEngine next,long now){
        // Publish the proposed plan/position only after a successful durable commit.
        try{writeState(next.checkpoint(now,bootCount),true);}
        catch(IllegalStateException error){saveWarning=error.getMessage();throw error;}
        engine=next;protectedState=false;pendingNotice=false;retryCheckpoint=false;saveWarning="";lastSave=now;
        FocusEngine.Snapshot current=engine.snapshot(now);
        lastStage=current.stageIndex;lastStatus=current.status;
        schedule(current);WorkspaceWidgetRenderer.updateAll(context);
    }
    private void autoSave(long now,boolean synchronous){
        if(protectedState)return;
        lastSave=now;
        try{
            writeState(engine.checkpoint(now,bootCount),synchronous);
            if(synchronous){retryCheckpoint=false;saveWarning="";}
        }catch(IllegalStateException error){
            // Preserve the running clock. A later snapshot may retry, even after completion.
            retryCheckpoint=true;saveWarning="专注进度未能保存，请检查存储空间。";
        }
    }
    private void writeState(FocusEngine.State state,boolean synchronous){
        SharedPreferences.Editor edit=prefs.edit().putString("name",state.name).putString("sequence",state.sequence).putInt("status",state.status).putInt("index",state.stageIndex).putLong("remaining",state.remainingMillis).putLong("anchor",state.anchorElapsed).putInt("boot",state.bootCount);
        if(synchronous)commitOrRestore(edit,STATE_KEYS,"无法保存专注操作，仍沿用原计划与进度。请检查存储空间。");
        else edit.apply(); // Best-effort periodic checkpoint, never clears a save warning.
    }
    @SuppressWarnings("unchecked")
    private void commitOrRestore(SharedPreferences.Editor edit,String[] keys,String message){
        // Android updates SharedPreferences' process cache before reporting disk
        // failure. Undo those fields so a later unrelated write cannot leak them.
        Map<String,?> previous=prefs.getAll();
        if(edit.commit())return;
        SharedPreferences.Editor undo=prefs.edit();
        for(String key:keys){
            Object value=previous.get(key);
            if(value==null)undo.remove(key);
            else if(value instanceof String)undo.putString(key,(String)value);
            else if(value instanceof Long)undo.putLong(key,(Long)value);
            else if(value instanceof Integer)undo.putInt(key,(Integer)value);
            else if(value instanceof Boolean)undo.putBoolean(key,(Boolean)value);
            else if(value instanceof Float)undo.putFloat(key,(Float)value);
            else if(value instanceof Set)undo.putStringSet(key,(Set<String>)value);
        }
        if(!undo.commit())throw new IllegalStateException("保存和回写都失败了，请检查存储空间后重试。");
        throw new IllegalStateException(message);
    }
    private PendingIntent boundaryIntent(){Intent intent=new Intent(context,FocusAlarmReceiver.class).setAction(ACTION_BOUNDARY);return PendingIntent.getBroadcast(context,7601,intent,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);}
    private void schedule(FocusEngine.Snapshot current){
        long at=current.running?current.endElapsedRealtime:-1;
        boolean exact=current.running&&enhanced&&canScheduleExact();
        int operation=registration.decide(at,exact);
        if(operation==FocusSchedule.KEEP)return;
        PendingIntent intent=boundaryIntent();
        try{
            alarmWarning="";
            if(operation==FocusSchedule.CANCEL)alarms.cancel(intent);
            else{
                // A new alarm for the same PendingIntent replaces the old one.
                // Do not cancel a working fallback before its replacement succeeds.
                if(exact)try{
                    alarms.setExactAndAllowWhileIdle(AlarmManager.ELAPSED_REALTIME_WAKEUP,at,intent);
                }catch(SecurityException revoked){
                    exact=false;
                    alarmWarning="精确闹钟不可用，暂用普通提醒，可能延迟。";
                }
                if(!exact)alarms.setAndAllowWhileIdle(AlarmManager.ELAPSED_REALTIME,at,intent);
            }
            registration.applied(at,exact);
        }catch(SecurityException|IllegalStateException failed){
            registration.invalidate();
            alarmWarning="系统没有完成闹钟设置，请重新打开专注页检查。";
        }
    }
    private void notifyStage(FocusEngine.Snapshot current){
        if(!notificationsEnabled())return;
        NotificationManager manager=(NotificationManager)context.getSystemService(Context.NOTIFICATION_SERVICE);if(manager==null)return;
        String channel=CHANNEL_ID;manager.createNotificationChannel(new NotificationChannel(channel,"番茄钟阶段提醒",NotificationManager.IMPORTANCE_DEFAULT));
        Intent open=new Intent(context,WorkspaceActivity.class).putExtra("page","focus");PendingIntent content=PendingIntent.getActivity(context,7602,open,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
        String title=current.status==FocusEngine.COMPLETED?"本轮专注计划已完成":current.label+"时间";
        Notification notification=new Notification.Builder(context,channel).setSmallIcon(android.R.drawable.ic_lock_idle_alarm).setContentTitle(title).setContentText(current.name+" · "+(current.status==FocusEngine.COMPLETED?"辛苦了，适当休息一下":current.nextLabel)).setContentIntent(content).setAutoCancel(true).setCategory(Notification.CATEGORY_ALARM).build();
        try{manager.notify(7602,notification);}catch(SecurityException ignored){reminderWarning="通知权限不可用，计时仍会继续。";}
    }
}
