package com.tritime.app;

import android.app.Application;

/** Initialize display cities before any activity, widget provider or alarm is created. */
public final class ShixuApplication extends Application {
    @Override public void onCreate(){
        super.onCreate();
        try{
            CivilRules.install(getAssets().open("transitions.bin"),android.icu.util.TimeZone.getTZDataVersion());
        }catch(java.io.IOException|RuntimeException error){
            android.util.Log.w("ShixuClock","Using installed time-zone rules",error);
        }
        CityPreferences.restore(this);
    }
}
