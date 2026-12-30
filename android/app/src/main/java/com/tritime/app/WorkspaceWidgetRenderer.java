package com.tritime.app;

import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProviderInfo;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.os.SystemClock;
import android.view.View;
import android.widget.RemoteViews;
import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneId;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;

/** New workspace widgets only. Existing clock providers and resources remain untouched. */
public final class WorkspaceWidgetRenderer {
    private WorkspaceWidgetRenderer() { }
    public static final int COMPACT=0,LARGE=1,FOCUS=2,FOCUS_STRIP=3,AGENDA_MODE=0,FOCUS_MODE=1;
    private static final String PREFS="workspace_widget_preferences";
    private static final Class<?>[] PROVIDERS={WorkspaceCompactWidgetProvider.class,WorkspaceLargeWidgetProvider.class,FocusWidgetProvider.class,FocusStripWidgetProvider.class};
    private static final int[] LAYOUTS={R.layout.workspace_widget_compact,R.layout.workspace_widget_large,R.layout.focus_widget_standalone,R.layout.focus_widget_strip};
    private static final int[] CLOCKS={R.id.workspace_clock_china,R.id.workspace_clock_finland,R.id.workspace_clock_west};
    private static final int[] CITIES={R.id.workspace_city_china,R.id.workspace_city_finland,R.id.workspace_city_west};
    private static final int[] DAYS={R.id.workspace_week_0,R.id.workspace_week_1,R.id.workspace_week_2,R.id.workspace_week_3,R.id.workspace_week_4,R.id.workspace_week_5,R.id.workspace_week_6};
    private static final String[] WEEK={"一","二","三","四","五","六","日"};
    private static final ZoneId BEIJING=TimeEngine.BEIJING;

    public static ComponentName provider(Context context,int kind){return new ComponentName(context,PROVIDERS[validKind(kind)]);}
    public static boolean isFocusOnly(int kind){return kind==FOCUS||kind==FOCUS_STRIP;}
    private static int validKind(int kind){if(kind<0||kind>=PROVIDERS.length)throw new IllegalArgumentException("未知工作台组件");return kind;}
    public static int kindForWidget(Context context,int widgetId){
        if(widgetId==AppWidgetManager.INVALID_APPWIDGET_ID)return -1;
        AppWidgetProviderInfo info=AppWidgetManager.getInstance(context).getAppWidgetInfo(widgetId);
        if(info==null)return -1;
        for(int kind=0;kind<PROVIDERS.length;kind++)if(provider(context,kind).equals(info.provider))return kind;
        return -1;
    }
    public static int mode(Context context,int widgetId,int kind){
        return isFocusOnly(kind)?FOCUS_MODE:context.getSharedPreferences(PREFS,Context.MODE_PRIVATE).getInt("mode_"+widgetId,AGENDA_MODE)==FOCUS_MODE?FOCUS_MODE:AGENDA_MODE;
    }
    public static boolean hasConfiguration(Context context,int widgetId){
        return context.getSharedPreferences(PREFS,Context.MODE_PRIVATE).contains("mode_"+widgetId);
    }
    public static void setMode(Context context,int widgetId,int mode){
        int kind=kindForWidget(context,widgetId);
        if(kind<0)throw new IllegalArgumentException("这个桌面组件已不存在，请重新添加。");
        int selected=isFocusOnly(kind)?FOCUS_MODE:mode==FOCUS_MODE?FOCUS_MODE:AGENDA_MODE;
        context.getSharedPreferences(PREFS,Context.MODE_PRIVATE).edit().putInt("mode_"+widgetId,selected).apply();
    }
    static void deleteConfiguration(Context context,int[] ids){
        android.content.SharedPreferences.Editor edit=context.getSharedPreferences(PREFS,Context.MODE_PRIVATE).edit();
        for(int id:ids)edit.remove("mode_"+id);edit.apply();
    }
    static void restoreConfiguration(Context context,int[] oldIds,int[] newIds,int kind){
        android.content.SharedPreferences.Editor edit=context.getSharedPreferences(PREFS,Context.MODE_PRIVATE).edit();
        int count=Math.min(oldIds.length,newIds.length);int[] modes=new int[count];
        for(int i=0;i<count;i++)modes[i]=mode(context,oldIds[i],kind);
        for(int oldId:oldIds){boolean retained=false;for(int newId:newIds)if(oldId==newId){retained=true;break;}if(!retained)edit.remove("mode_"+oldId);}
        for(int i=0;i<count;i++)edit.putInt("mode_"+newIds[i],modes[i]);
        edit.apply();
    }
    public static void updateAll(Context context){
        Context app=context.getApplicationContext();
        AppWidgetManager manager=AppWidgetManager.getInstance(app);
        Data data=new Data();
        for(int kind=0;kind<PROVIDERS.length;kind++)
            updateGroup(app,manager,manager.getAppWidgetIds(provider(app,kind)),kind,data);
    }
    static void updateGroup(Context context,AppWidgetManager manager,int[] ids,int kind){
        updateGroup(context,manager,ids,kind,new Data());
    }
    private static void updateGroup(Context context,AppWidgetManager manager,int[] ids,int kind,Data data){
        for(int id:ids){
            int selected=mode(context,id,kind);
            data.load(context,selected);
            manager.updateAppWidget(id,forHost(context,kind,id,selected,manager.getAppWidgetOptions(id),data));
        }
    }
    public static void updateWidget(Context context,int widgetId){
        int kind=kindForWidget(context,widgetId);
        if(kind>=0)updateGroup(context,AppWidgetManager.getInstance(context),new int[]{widgetId},kind);
    }
    public static RemoteViews preview(Context context,int kind,int mode){
        Bundle options=new Bundle();
        options.putInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT,kind==LARGE?340:kind==FOCUS_STRIP?66:190);
        int selected=isFocusOnly(kind)?FOCUS_MODE:mode;
        Data data=new Data();data.load(context,selected);
        return create(context,validKind(kind),AppWidgetManager.INVALID_APPWIDGET_ID,selected,options,data);
    }
    private static final class Data {
        Instant now=Instant.now();
        LocalDate today=now.atZone(BEIJING).toLocalDate();
        List<PlannerData.Agenda> agenda;
        FocusEngine.Snapshot focus;
        boolean recovery;
        void load(Context context,int mode){
            if(mode==FOCUS_MODE){
                if(focus==null){
                    FocusController controller=FocusController.get(context);
                    focus=controller.snapshot();recovery=controller.needsRecovery();
                }
            }else if(agenda==null){
                try(WorkspaceStore store=new WorkspaceStore(context)){agenda=store.agenda(today);}
            }
        }
    }
    // Hosts report the shorter landscape and taller portrait allocations together.
    // Let the launcher select the layout when rotating, without a new process wakeup.
    private static RemoteViews forHost(Context context,int kind,int id,int mode,Bundle options,Data data){
        int shortHeight=options.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT);
        int tallHeight=options.getInt(AppWidgetManager.OPTION_APPWIDGET_MAX_HEIGHT);
        if(kind==FOCUS_STRIP || shortHeight<=0 || tallHeight<=shortHeight)
            return create(context,kind,id,mode,options,data);
        Bundle portrait=new Bundle(options);
        portrait.putInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT,tallHeight);
        return new RemoteViews(create(context,kind,id,mode,options,data),create(context,kind,id,mode,portrait,data));
    }
    private static RemoteViews create(Context context,int kind,int widgetId,int mode,Bundle options,Data data){
        RemoteViews views=new RemoteViews(context.getPackageName(),LAYOUTS[kind]);
        int height=options.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT,kind==LARGE?340:kind==FOCUS_STRIP?66:190);
        boolean focus=isFocusOnly(kind)||mode==FOCUS_MODE;
        PendingIntent open=open(context,widgetId,focus?"focus":"today",null);
        views.setOnClickPendingIntent(R.id.workspace_widget_root,open);
        if(!isFocusOnly(kind)){
            for(int i=0;i<CLOCKS.length;i++){
                String displayZone=TimeEngine.city(i).launcherZone(data.now);
                views.setString(CLOCKS[i],"setTimeZone",displayZone);
                views.setCharSequence(CLOCKS[i],"setFormat12Hour",i==0?"HH:mm:ss":"HH:mm");
                views.setCharSequence(CLOCKS[i],"setFormat24Hour",i==0?"HH:mm:ss":"HH:mm");
                views.setString(CITIES[i],"setTimeZone",displayZone);
                ClockCity place=TimeEngine.city(i);
                String shortName=TimeEngine.isDefault()&&i==2?"美西":place.shortName;
                String format=CompactWidgetMetadata.quotedLiteral(shortName+" ")+"M/d";
                views.setCharSequence(CITIES[i],"setFormat12Hour",format);
                views.setCharSequence(CITIES[i],"setFormat24Hour",format);
            }
            views.setViewVisibility(R.id.workspace_agenda_content,focus?View.GONE:View.VISIBLE);
            views.setViewVisibility(R.id.workspace_focus_host,focus?View.VISIBLE:View.GONE);
            views.setTextViewText(R.id.workspace_content_heading,focus?"番茄专注 · 与应用同步":data.today.format(DateTimeFormatter.ofPattern("M月d日 EEE",Locale.CHINA))+" · 北京时间");
            views.setViewVisibility(R.id.workspace_content_heading,kind==COMPACT&&height<130?View.GONE:View.VISIBLE);
            if(!focus){
                views.setChronometer(R.id.workspace_focus_clock,0L,"%s",false);
                views.setViewVisibility(R.id.workspace_focus_clock,View.GONE);
            }else views.removeAllViews(R.id.workspace_agenda_content);
            if(kind==LARGE){
                views.setViewVisibility(R.id.workspace_week_strip,focus?View.GONE:View.VISIBLE);
                LocalDate monday=data.today.minusDays(data.today.getDayOfWeek().getValue()-1);
                for(int i=0;i<7;i++){
                    LocalDate date=monday.plusDays(i);views.setTextViewText(DAYS[i],WEEK[i]+"\n"+date.getDayOfMonth());
                    views.setTextColor(DAYS[i],date.equals(data.today)?0xff176d67:0xff61726c);
                    views.setOnClickPendingIntent(DAYS[i],open(context,widgetId,"calendar",date));
                }
                views.setTextViewText(R.id.workspace_footer,focus?"点击调整专注计划":"点击查看完整日程与事项");
            }
            if(!focus)renderAgenda(context,views,widgetId,data,kind==LARGE?Math.max(1,Math.min(5,(height-155)/44)):height<174?1:2);
        }
        // Launchers may reapply the same layout after a resize or a mode switch.
        // Write both sides of each mutable property, including the base padding.
        boolean compactFocus=focus && ((kind==FOCUS&&height<155)||(kind==COMPACT&&height<170)||(kind==LARGE&&height<260));
        if(kind!=FOCUS_STRIP){
            int x=dp(context,compactFocus?10:kind==COMPACT?12:kind==LARGE?14:13);
            int y=dp(context,compactFocus?8:kind==COMPACT?9:kind==LARGE?13:11);
            views.setViewPadding(R.id.workspace_widget_root,x,y,x,y);
            int visibility=compactFocus?View.GONE:View.VISIBLE;
            if(kind==FOCUS)views.setViewVisibility(R.id.workspace_content_heading,visibility);
            views.setViewVisibility(R.id.workspace_focus_hint,visibility);
            views.setViewVisibility(R.id.workspace_focus_detail,visibility);
            views.setViewVisibility(R.id.workspace_focus_progress,visibility);
        }
        if(focus)renderFocus(context,views,widgetId,kind,data);
        return views;
    }
    private static void renderAgenda(Context context,RemoteViews views,int id,Data data,int limit){
        views.removeAllViews(R.id.workspace_agenda_content);
        List<PlannerData.Agenda> selected=new ArrayList<>();
        int minute=data.now.atZone(BEIJING).getHour()*60+data.now.atZone(BEIJING).getMinute();
        for(PlannerData.Agenda item:data.agenda)if(!item.completed && (item.startMinute<0||item.endMinute>minute))selected.add(item);

        if(selected.isEmpty()){
            RemoteViews empty=new RemoteViews(context.getPackageName(),R.layout.workspace_widget_agenda_row);
            empty.setTextViewText(R.id.workspace_row_title,data.agenda.isEmpty()?"今天暂无安排":"今天的安排已结束");empty.setTextViewText(R.id.workspace_row_detail,"点击添加课程与事项");
            views.addView(R.id.workspace_agenda_content,empty);return;
        }
        for(int i=0;i<Math.min(limit,selected.size());i++){
            PlannerData.Agenda item=selected.get(i);RemoteViews row=new RemoteViews(context.getPackageName(),R.layout.workspace_widget_agenda_row);
            row.setTextViewText(R.id.workspace_row_title,(item.important?"• ":"")+item.title);
            String detail=item.startMinute<0?"日期事项":minute(item.startMinute)+"–"+minute(item.endMinute);
            if(item.location!=null&&!item.location.trim().isEmpty())detail+=" · "+item.location;
            row.setTextViewText(R.id.workspace_row_detail,detail);
            row.setContentDescription(R.id.workspace_agenda_row,item.title+"，"+detail+"，北京时间");
            row.setOnClickPendingIntent(R.id.workspace_agenda_row,open(context,id,"today",null));
            views.addView(R.id.workspace_agenda_content,row);
        }
    }
    private static void renderFocus(Context context,RemoteViews views,int id,int kind,Data data){
        FocusEngine.Snapshot focus=data.focus;
        views.setViewVisibility(R.id.workspace_focus_clock,focus.running?View.VISIBLE:View.GONE);
        views.setViewVisibility(R.id.workspace_focus_value,focus.running?View.GONE:View.VISIBLE);
        views.setChronometerCountDown(R.id.workspace_focus_clock,false);
        views.setChronometer(R.id.workspace_focus_clock,SystemClock.elapsedRealtime()-Math.max(0,focus.elapsedMillis),"%s",focus.running);
        views.setTextViewText(R.id.workspace_focus_value,focus.status==FocusEngine.COMPLETED?"完成":duration(focus.remainingMillis));
        String stage=(focus.status==FocusEngine.PAUSED?"已暂停 · ":focus.running?"已"+focus.label+" · ":"")+"第 "+(focus.stageIndex+1)+"/"+focus.stageCount+" 段";
        views.setTextViewText(R.id.workspace_focus_hint,stage);
        String detail="本段目标 "+Math.max(1,(focus.stageDurationMillis+59999)/60000)+" 分钟";
        if(focus.running)detail+=" · 预计 "+data.now.plusMillis(Math.max(0,focus.remainingMillis)).atZone(BEIJING).format(DateTimeFormatter.ofPattern("HH:mm"))+" 结束";
        else if(focus.nextLabel!=null&&!focus.nextLabel.trim().isEmpty())detail+=" · 下段"+focus.nextLabel;
        if(focus.status==FocusEngine.COMPLETED)detail="计划已完成，点击开始新一轮";
        views.setTextViewText(R.id.workspace_focus_detail,detail);
        views.setTextViewText(R.id.workspace_focus_toggle,focus.running?"暂停":focus.status==FocusEngine.PAUSED?"继续":"开始");
        views.setContentDescription(R.id.workspace_focus_toggle,(focus.running?"暂停":"开始或继续")+focus.label+"，"+stage);
        views.setProgressBar(R.id.workspace_focus_progress,1000,(int)Math.max(0,Math.min(1000,focus.progress*1000)),false);
        views.setOnClickPendingIntent(R.id.workspace_focus_toggle,toggle(context,id));
        if(kind==FOCUS_STRIP){
            views.setTextViewText(R.id.workspace_content_heading,focus.running?"已"+focus.label:focus.status==FocusEngine.PAUSED?"剩余 · "+focus.label:focus.status==FocusEngine.COMPLETED?"计划完成":"番茄专注");
            views.setTextViewText(R.id.workspace_focus_hint,"第 "+(focus.stageIndex+1)+"/"+focus.stageCount+" 段");
        }
        if(data.recovery){
            views.setTextViewText(R.id.workspace_focus_toggle,"修复");
            views.setContentDescription(R.id.workspace_focus_toggle,"打开专注页修复存档");
            views.setOnClickPendingIntent(R.id.workspace_focus_toggle,open(context,id,"focus",null));
        }
    }
    private static PendingIntent toggle(Context context,int id){
        Intent action=new Intent(context,WorkspaceWidgetActionReceiver.class).setAction(WorkspaceWidgetActionReceiver.ACTION_TOGGLE)
            .setData(Uri.parse("shixu://workspace/focus/"+id)).putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID,id);
        return PendingIntent.getBroadcast(context,id,action,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
    }
    private static PendingIntent open(Context context,int id,String page,LocalDate date){
        Intent intent=new Intent(context,WorkspaceActivity.class).setAction(Intent.ACTION_VIEW)
            .setData(Uri.parse("shixu://workspace/"+id+"/"+page+"/"+(date==null?"current":date))).putExtra("page",page)
            .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP);
        if(date!=null)intent.putExtra("date",date.toString());
        return PendingIntent.getActivity(context,id,intent,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
    }
    private static int dp(Context context,int value){return Math.round(value*context.getResources().getDisplayMetrics().density);}
    private static String duration(long millis){long seconds=Math.max(0,(millis+999)/1000);return String.format(Locale.ROOT,"%02d:%02d",seconds/60,seconds%60);}
    private static String minute(int minute){return String.format(Locale.ROOT,"%02d:%02d",minute/60,minute%60);}
}
