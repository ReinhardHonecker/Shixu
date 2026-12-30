package com.tritime.app;

import android.content.Context;
import android.content.SharedPreferences;
import java.io.IOException;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;

/** One preference for the whole ordered selection. Clock changes never rewrite the planner. */
final class CityPreferences {
    private static final String FILE="clock_cities", KEY="selected_v1";
    private static ClockDirectory directory;
    private static String warning="";
    private CityPreferences(){}
    static synchronized ClockDirectory directory(Context context){
        if(directory==null){
            try{directory=new ClockDirectory(new InputStreamReader(context.getAssets().open("cities.tsv"),StandardCharsets.UTF_8));}
            catch(IOException e){throw new IllegalStateException("无法读取城市目录，请重新安装时序。",e);}
        }
        return directory;
    }
    static String warning(){return warning;}
    static void restore(Context context){
        warning="";
        try{
            String saved=context.getSharedPreferences(FILE,Context.MODE_PRIVATE).getString(KEY,null);
            TimeEngine.select(saved==null?TimeEngine.defaults():directory(context).decode(saved));
        }catch(IllegalArgumentException|IllegalStateException|ClassCastException problem){
            TimeEngine.select(TimeEngine.defaults());
            warning="保存的城市暂不可用，已显示默认三地。请重新选择城市。";
        }
    }
    static void save(Context context,ClockCity[] draft){
        String next=ClockDirectory.encode(draft);
        ClockCity[] verified=directory(context).decode(next);
        SharedPreferences preferences=context.getSharedPreferences(FILE,Context.MODE_PRIVATE);
        if(!preferences.edit().putString(KEY,next).commit())throw new IllegalStateException("保存失败，请检查设备存储空间。");
        warning="";
        TimeEngine.select(verified);
    }
    static boolean refreshWidgets(Context context){
        // Submit the two widget families independently if the launcher is temporarily busy.
        boolean refreshed=true;
        try{WidgetRenderer.updateAll(context);}catch(RuntimeException failure){refreshed=false;}
        try{CompactMetadataRefreshReceiver.schedule(context);}catch(RuntimeException failure){refreshed=false;}
        try{WorkspaceWidgetRenderer.updateAll(context);}catch(RuntimeException failure){refreshed=false;}
        return refreshed;
    }
}
