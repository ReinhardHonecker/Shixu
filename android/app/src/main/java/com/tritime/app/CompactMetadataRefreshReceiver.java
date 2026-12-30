package com.tritime.app;

import android.app.AlarmManager;
import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import java.time.Instant;

/** Refresh native clock bindings at rule changes. The launcher owns all ticking. */
public final class CompactMetadataRefreshReceiver extends BroadcastReceiver {
    private static PendingIntent callback(Context context){
        return PendingIntent.getBroadcast(context,2400,
            new Intent(context,CompactMetadataRefreshReceiver.class).setAction("com.tritime.app.REFRESH_COMPACT_METADATA"),
            PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
    }
    public static void cancel(Context context){
        AlarmManager alarm=(AlarmManager)context.getSystemService(Context.ALARM_SERVICE);
        if(alarm!=null)alarm.cancel(callback(context));
    }
    public static void schedule(Context context){
        AppWidgetManager widgets=AppWidgetManager.getInstance(context);
        boolean active=false;
        for(int i=0;i<4;i++)active|=widgets.getAppWidgetIds(WidgetRenderer.provider(context,i)).length>0;
        boolean hasAgenda=false;
        for(int kind=0;kind<2;kind++){
            for(int id:widgets.getAppWidgetIds(WorkspaceWidgetRenderer.provider(context,kind))){
                active=true;
                hasAgenda|=WorkspaceWidgetRenderer.mode(context,id,kind)==WorkspaceWidgetRenderer.AGENDA_MODE;
            }
        }
        if(!active){cancel(context);return;}
        Instant now=Instant.now();
        Instant next=CompactWidgetMetadata.nextTransition(now);
        if(hasAgenda){
            try(WorkspaceStore store=new WorkspaceStore(context)){
                next=CivilRules.earlier(next,store.nextRefresh(now));
            }catch(android.database.sqlite.SQLiteException error){
                next=CivilRules.earlier(next,now.plusSeconds(1800));
            }
        }
        if(next==null){cancel(context);return;}
        AlarmManager alarm=(AlarmManager)context.getSystemService(Context.ALARM_SERVICE);
        // Non-wakeup and inexact: no exact-alarm permission or always-running service.
        // The 30-minute provider refresh is a fallback; date and second hands remain native.
        if(alarm!=null)alarm.set(AlarmManager.RTC,next.plusSeconds(1).toEpochMilli(),callback(context));
    }
    @Override public void onReceive(Context context,Intent intent){
        try{
            WidgetRenderer.updateAll(context);
            WorkspaceWidgetRenderer.updateAll(context);
        }finally{schedule(context);}
    }
}
