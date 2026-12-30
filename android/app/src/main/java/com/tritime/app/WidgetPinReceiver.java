package com.tritime.app;

import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProviderInfo;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.widget.Toast;

/** Explicit PendingIntent callback; never treat a pin request as successful by itself. */
public final class WidgetPinReceiver extends BroadcastReceiver {
    @Override public void onReceive(Context context,Intent intent){
        int id=intent.getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID,AppWidgetManager.INVALID_APPWIDGET_ID);
        AppWidgetProviderInfo info=AppWidgetManager.getInstance(context).getAppWidgetInfo(id);
        if(info!=null&&context.getPackageName().equals(info.provider.getPackageName())){
            WidgetRenderer.updateAll(context);
            Toast.makeText(context,"三地时钟已添加到桌面",Toast.LENGTH_SHORT).show();
        }
    }
}
