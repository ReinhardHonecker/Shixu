package com.tritime.app;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.view.MotionEvent;
import android.view.View;
import java.time.LocalDate;
import java.time.ZonedDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.function.Consumer;

/** A local 24-hour Beijing timeline; no timer or persistent state is owned by the view. */
public final class DayTimelineView extends View {
    private final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
    private final List<PlannerData.Agenda> items=new ArrayList<>();
    private final List<RectF> hits=new ArrayList<>();
    private int[][] lanes=new int[0][];
    private LocalDate date;
    private Consumer<PlannerData.Agenda> activated;
    public DayTimelineView(Context context){super(context);setClickable(true);}
    private float dp(float value){return value*getResources().getDisplayMetrics().density;}
    private float sp(float value){return value*getResources().getDisplayMetrics().scaledDensity;}
    public void setItems(LocalDate selected,List<PlannerData.Agenda> agenda,Consumer<PlannerData.Agenda> action){
        date=selected;activated=action;items.clear();hits.clear();
        for(PlannerData.Agenda item:agenda)if(item.startMinute>=0)items.add(item);
        int[] starts=new int[items.size()],ends=new int[items.size()];
        StringBuilder accessible=new StringBuilder("北京时间一日时间条。");
        for(int i=0;i<items.size();i++){PlannerData.Agenda item=items.get(i);starts[i]=item.startMinute;ends[i]=item.endMinute;accessible.append(item.title).append(' ').append(time(starts[i])).append('—').append(time(ends[i])).append(' ').append(item.location).append('。');}
        lanes=TimelineLayout.assign(starts,ends);setContentDescription(accessible);invalidate();
    }
    public static String time(int minute){return String.format(java.util.Locale.ROOT,"%02d:%02d",minute/60,minute%60);}
    @Override protected void onMeasure(int width,int height){setMeasuredDimension(MeasureSpec.getSize(width),(int)dp(24*52+28));}
    @Override protected void onDraw(Canvas canvas){
        super.onDraw(canvas);float left=dp(46),top=dp(12),hour=dp(52),right=getWidth()-dp(6);
        paint.setTypeface(Typeface.create("sans-serif",Typeface.NORMAL));paint.setTextSize(sp(10));
        for(int h=0;h<=24;h++){float y=top+h*hour;paint.setColor(0xffe6eeea);paint.setStrokeWidth(dp(1));canvas.drawLine(left,y,right,y,paint);paint.setColor(0xff61726c);canvas.drawText(String.format(java.util.Locale.ROOT,"%02d:00",h),0,y+dp(4),paint);}
        hits.clear();
        for(int i=0;i<items.size();i++){
            PlannerData.Agenda item=items.get(i);float width=(right-left)/Math.max(1,lanes[i][1]);
            float intervalHeight=(item.endMinute-item.startMinute)*hour/60;
            RectF rect=new RectF(left+lanes[i][0]*width+dp(3),top+item.startMinute*hour/60,right-(lanes[i][1]-lanes[i][0]-1)*width-dp(2),top+item.endMinute*hour/60-Math.min(dp(1),intervalHeight*.1f));hits.add(rect);
            paint.setColor(0xffe8f3ed);canvas.drawRoundRect(rect,dp(7),dp(7),paint);
            int save=canvas.save();canvas.clipRect(rect);paint.setColor(0xff183934);paint.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));paint.setTextSize(sp(12));
            canvas.drawText(shorten(item.title,paint,rect.width()-dp(12)),rect.left+dp(6),rect.top+dp(17),paint);
            paint.setTypeface(Typeface.create("sans-serif",Typeface.NORMAL));paint.setTextSize(sp(10));paint.setColor(0xff47685f);
            canvas.drawText(shorten(time(item.startMinute)+"—"+time(item.endMinute),paint,rect.width()-dp(12)),rect.left+dp(6),rect.top+dp(33),paint);
            canvas.drawText(shorten(item.location==null?"":item.location,paint,rect.width()-dp(12)),rect.left+dp(6),rect.top+dp(48),paint);canvas.restoreToCount(save);
        }
        ZonedDateTime now=ZonedDateTime.now(TimeEngine.BEIJING);
        if(date!=null&&date.equals(now.toLocalDate())){float y=top+(now.getHour()*60+now.getMinute())*hour/60;paint.setColor(0xffb26144);paint.setStrokeWidth(dp(2));canvas.drawLine(left,y,right,y,paint);canvas.drawCircle(left,y,dp(3),paint);}
    }
    private static String shorten(String text,Paint paint,float width){if(width<=0)return "";if(paint.measureText(text)<=width)return text;int end=paint.breakText(text,true,Math.max(0,width-paint.measureText("…")),null);return text.substring(0,end)+"…";}
    @Override public boolean onTouchEvent(MotionEvent event){if(event.getAction()==MotionEvent.ACTION_UP){for(int i=0;i<hits.size();i++)if(hits.get(i).contains(event.getX(),event.getY())){performClick();if(activated!=null)activated.accept(items.get(i));return true;}}return super.onTouchEvent(event);}
    @Override public boolean performClick(){super.performClick();return true;}
}
