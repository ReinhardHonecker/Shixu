package com.tritime.app;

import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.graphics.Paint;
import android.graphics.Typeface;
import android.util.DisplayMetrics;
import android.util.TypedValue;
import android.widget.RemoteViews;

/** Native TextClocks tick in the launcher process, including after this app exits. */
public final class WidgetRenderer {
    private WidgetRenderer() { }
    public static final int COMPACT=0, VERTICAL=1, DARK=2, STRIP=3;
    public static final int[] LAYOUTS={R.layout.widget_tritime_compact,R.layout.widget_tritime_vertical,R.layout.widget_tritime_dark,R.layout.widget_tritime_strip};
    private static final Class<?>[] PROVIDERS={CompactClockWidgetProvider.class,VerticalClockWidgetProvider.class,DarkClockWidgetProvider.class,StripClockWidgetProvider.class};
    private static final int[] CLOCKS={R.id.clock_china,R.id.clock_finland,R.id.clock_eastern};
    private static final int[] DATES={R.id.date_china,R.id.date_finland,R.id.date_eastern};

    private static final int[] COMPACT_LABELS={R.id.compact_city_china,R.id.compact_city_finland,R.id.compact_city_eastern};
    private static final int[] CITY_LABELS={R.id.clock_city_first,R.id.clock_city_second,R.id.clock_city_third};
    public static ComponentName provider(Context context,int style){return new ComponentName(context,PROVIDERS[valid(style)]);}
    private static int valid(int style){if(style<0||style>=LAYOUTS.length)throw new IllegalArgumentException("Unknown widget style");return style;}
    public static RemoteViews create(Context context,int style){
        return create(context,style,style==VERTICAL?130:220);
    }
    private static String caption(ClockCity city,int style,int slot,int widthDp,Paint paint,float density){
        if(style==STRIP && TimeEngine.isDefault())return city.region;
        // Account for the host font scale, date column, dividers and label padding.
        float roomDp=style==COMPACT?(widthDp-24)*0.35f-6:
            style==STRIP?(widthDp-46)/3f-28:
            style==VERTICAL?widthDp-28:slot==0?widthDp-32:(widthDp-57)/2f;
        float available=roomDp*density-2;
        String full=style==STRIP?city.name:city.widgetLabel();
        if(paint.measureText(full)<=available)return full;
        if(paint.measureText(city.name)<=available)return city.name;
        String shortName=city.shortName;
        if(paint.measureText(shortName)<=available)return shortName;
        int count=shortName.length()-1;
        while(count>2 && paint.measureText(shortName.substring(0,count)+"…")>available)count--;
        return shortName.substring(0,Math.max(1,count))+"…";
    }
    static RemoteViews create(Context context,int style,int minWidthDp){
        valid(style);
        RemoteViews views=new RemoteViews(context.getPackageName(),LAYOUTS[style]);
        java.time.Instant now=java.time.Instant.now();
        DisplayMetrics metrics=context.getResources().getDisplayMetrics();
        Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
        paint.setTypeface(Typeface.create("sans-serif-medium",Typeface.BOLD));
        paint.setTextSize(Math.round(TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_SP,style==STRIP?7:8,metrics)));
        for(int i=0;i<3;i++){
            ClockCity city=TimeEngine.city(i);
            int label=(style==COMPACT?COMPACT_LABELS:CITY_LABELS)[i];
            String title=caption(city,style,i,minWidthDp,paint,metrics.density);
            views.setTextViewText(label,title);
            views.setContentDescription(label,city.label());
            String format=style==COMPACT||style==VERTICAL||(style==DARK&&i==0)?"HH:mm:ss":"HH:mm";
            String displayZone=city.launcherZone(now);
            views.setString(CLOCKS[i],"setTimeZone",displayZone);
            views.setCharSequence(CLOCKS[i],"setFormat12Hour",format);
            views.setCharSequence(CLOCKS[i],"setFormat24Hour",format);
            views.setString(DATES[i],"setTimeZone",displayZone);
            String dateFormat=style==COMPACT?CompactWidgetMetadata.datePattern(i,now):style==STRIP?"MM/dd":"MM/dd EEE";
            views.setCharSequence(DATES[i],"setFormat12Hour",dateFormat);
            views.setCharSequence(DATES[i],"setFormat24Hour",dateFormat);
        }
        Intent open=new Intent(context,MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP);
        PendingIntent click=PendingIntent.getActivity(context,100+style,open,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
        views.setOnClickPendingIntent(android.R.id.background,click);
        return views;
    }
    static void update(Context context,AppWidgetManager manager,int id,int style){
        int minimum=style==VERTICAL?130:220;
        int width=manager.getAppWidgetOptions(id).getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_WIDTH,minimum);
        manager.updateAppWidget(id,create(context,style,Math.max(minimum,width)));
    }
    public static void updateAll(Context context){
        AppWidgetManager manager=AppWidgetManager.getInstance(context);
        for(int style=0;style<LAYOUTS.length;style++){
            int[] ids=manager.getAppWidgetIds(provider(context,style));
            for(int id:ids)update(context,manager,id,style);
        }
    }
}
