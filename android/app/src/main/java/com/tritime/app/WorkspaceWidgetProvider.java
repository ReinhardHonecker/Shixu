package com.tritime.app;

import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.content.Context;
import android.content.Intent;
import android.os.Bundle;

/** Shared lifecycle for the added workspace widgets, never for existing clock widgets. */
public abstract class WorkspaceWidgetProvider extends AppWidgetProvider {
    protected abstract int kind();
    @Override public void onUpdate(Context context,AppWidgetManager manager,int[] ids){
        WorkspaceWidgetRenderer.updateGroup(context,manager,ids,kind());
        if(!WorkspaceWidgetRenderer.isFocusOnly(kind()))CompactMetadataRefreshReceiver.schedule(context);
    }
    @Override public void onDisabled(Context context){
        if(!WorkspaceWidgetRenderer.isFocusOnly(kind()))CompactMetadataRefreshReceiver.schedule(context);
    }
    @Override public void onAppWidgetOptionsChanged(Context context,AppWidgetManager manager,int id,Bundle options){WorkspaceWidgetRenderer.updateWidget(context,id);}
    @Override public void onDeleted(Context context,int[] ids){WorkspaceWidgetRenderer.deleteConfiguration(context,ids);if(!WorkspaceWidgetRenderer.isFocusOnly(kind()))CompactMetadataRefreshReceiver.schedule(context);}
    @Override public void onRestored(Context context,int[] oldIds,int[] newIds){WorkspaceWidgetRenderer.restoreConfiguration(context,oldIds,newIds,kind());onUpdate(context,AppWidgetManager.getInstance(context),newIds);}
    @Override public void onReceive(Context context,Intent intent){
        super.onReceive(context,intent);
        String action=intent.getAction();
        if(Intent.ACTION_TIME_CHANGED.equals(action)||Intent.ACTION_TIMEZONE_CHANGED.equals(action)||Intent.ACTION_DATE_CHANGED.equals(action)||Intent.ACTION_LOCALE_CHANGED.equals(action)||Intent.ACTION_MY_PACKAGE_REPLACED.equals(action)){
            AppWidgetManager manager=AppWidgetManager.getInstance(context);
            int[] ids=manager.getAppWidgetIds(WorkspaceWidgetRenderer.provider(context,kind()));
            if(ids.length>0)onUpdate(context,manager,ids);
        }
    }
}
