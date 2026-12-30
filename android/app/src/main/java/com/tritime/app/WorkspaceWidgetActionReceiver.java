package com.tritime.app;

import android.appwidget.AppWidgetManager;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.widget.Toast;

/** Explicit PendingIntents only; validates the actual installed widget owner. */
public final class WorkspaceWidgetActionReceiver extends BroadcastReceiver {
    public static final String ACTION_TOGGLE="com.tritime.app.WORKSPACE_FOCUS_TOGGLE";
    public static final String ACTION_PINNED="com.tritime.app.WORKSPACE_WIDGET_PINNED";
    @Override public void onReceive(Context context,Intent intent){
        if(intent==null)return;
        int id=intent.getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID,AppWidgetManager.INVALID_APPWIDGET_ID);
        try{
            int kind=WorkspaceWidgetRenderer.kindForWidget(context,id);if(kind<0)return;
            if(ACTION_TOGGLE.equals(intent.getAction())){
                if(WorkspaceWidgetRenderer.mode(context,id,kind)!=WorkspaceWidgetRenderer.FOCUS_MODE)return;
                FocusController controller=FocusController.get(context);
                if(controller.needsRecovery()){
                    Toast.makeText(context,"请打开时序的「专注」页，确认保存新计划后再开始计时。",Toast.LENGTH_LONG).show();
                    return;
                }
                controller.toggle();
            }
            else if(ACTION_PINNED.equals(intent.getAction())){
                if(kind!=intent.getIntExtra("kind",-1))return;
                // A launcher may finish an explicit configuration before this callback.
                // Preserve that user choice instead of applying the gallery default over it.
                if(!WorkspaceWidgetRenderer.hasConfiguration(context,id))WorkspaceWidgetRenderer.setMode(context,id,intent.getIntExtra("mode",WorkspaceWidgetRenderer.AGENDA_MODE));
                WorkspaceWidgetRenderer.updateWidget(context,id);
                if(!WorkspaceWidgetRenderer.isFocusOnly(kind))CompactMetadataRefreshReceiver.schedule(context);
            }
        }catch(IllegalArgumentException|IllegalStateException error){
            Toast.makeText(context,error.getMessage(),Toast.LENGTH_LONG).show();
        }catch(ClassCastException|SecurityException error){
            Toast.makeText(context,"暂时无法读取组件设置，请打开时序检查。",Toast.LENGTH_LONG).show();
        }
    }
}
