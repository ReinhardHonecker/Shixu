package com.tritime.app;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.util.Log;
import android.os.Build;
import android.app.AlarmManager;

/** Sparse boundary/boot refresh; never starts a background ticker or service. */
public final class FocusAlarmReceiver extends BroadcastReceiver {
    @Override public void onReceive(Context context,Intent intent){
        String action=intent==null?null:intent.getAction();
        if(Build.VERSION.SDK_INT>=31 && AlarmManager.ACTION_SCHEDULE_EXACT_ALARM_PERMISSION_STATE_CHANGED.equals(action)){
            // The access may already have been revoked again when we receive the grant.
            AlarmManager manager=context.getSystemService(AlarmManager.class);
            if(manager==null||!manager.canScheduleExactAlarms())return;
        }else if(Intent.ACTION_BOOT_COMPLETED.equals(action)||Intent.ACTION_MY_PACKAGE_REPLACED.equals(action)){
            try{
                WidgetRenderer.updateAll(context);
                CompactMetadataRefreshReceiver.schedule(context);
            }catch(RuntimeException error){Log.w("ShixuClock","Clock refresh postponed",error);}
        }else if(!FocusController.ACTION_BOUNDARY.equals(action)&&!Intent.ACTION_TIME_CHANGED.equals(action)
            &&!Intent.ACTION_TIMEZONE_CHANGED.equals(action))return;
        try{
            FocusController controller=FocusController.get(context);
            if(FocusController.ACTION_BOUNDARY.equals(action))controller.boundaryDelivered();
            else controller.refresh();
        }catch(RuntimeException error){Log.w("ShixuFocus","Focus refresh could not be completed",error);}
    }
}
