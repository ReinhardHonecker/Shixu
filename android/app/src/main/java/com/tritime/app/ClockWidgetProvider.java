package com.tritime.app;

import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.content.Context;
import android.content.Intent;
import android.os.Bundle;

/** Native views tick in the launcher. Recheck city bindings at time-zone transitions. */
public abstract class ClockWidgetProvider extends AppWidgetProvider {
    protected abstract int style();
    @Override public void onUpdate(Context context,AppWidgetManager manager,int[] ids){
        for(int id:ids)WidgetRenderer.update(context,manager,id,style());
        CompactMetadataRefreshReceiver.schedule(context);
    }
    @Override public void onAppWidgetOptionsChanged(Context context,AppWidgetManager manager,int id,Bundle options){
        WidgetRenderer.update(context,manager,id,style());
    }
    @Override public void onDeleted(Context context,int[] ids){
        CompactMetadataRefreshReceiver.schedule(context);
    }
    @Override public void onDisabled(Context context){
        CompactMetadataRefreshReceiver.schedule(context);
    }
    @Override public void onReceive(Context context,Intent intent){
        super.onReceive(context,intent);
        String action=intent.getAction();
        if(Intent.ACTION_TIME_CHANGED.equals(action)||Intent.ACTION_TIMEZONE_CHANGED.equals(action)
            ||Intent.ACTION_LOCALE_CHANGED.equals(action)||Intent.ACTION_MY_PACKAGE_REPLACED.equals(action)){
            AppWidgetManager manager=AppWidgetManager.getInstance(context);
            int[] ids=manager.getAppWidgetIds(WidgetRenderer.provider(context,style()));
            if(ids.length>0)onUpdate(context,manager,ids);
        }
    }
}
