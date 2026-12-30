package com.tritime.app;

import android.app.Activity;
import android.app.DatePickerDialog;
import android.app.TimePickerDialog;
import android.content.ClipData;
import android.content.Intent;
import android.content.ClipboardManager;
import android.content.SharedPreferences;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.Build;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.view.WindowInsets;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.SeekBar;
import android.widget.TextView;
import android.widget.Toast;
import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.time.ZoneOffset;
import java.time.ZonedDateTime;
import java.util.List;
import java.util.Locale;

/** Offline native Android UI. Every conversion uses TimeEngine, never a fixed hour offset. */
public final class MainActivity extends Activity {
    private static final int BG=0xfff7f7f2, PAPER=0xffffffff, INK=0xff183934, MUTED=0xff61726c,
        TEAL=0xff176d67, LIGHT=0xffe7f1eb, BORDER=0xffdde5de, ERROR=0xff8b352b, ERROR_BG=0xffffeee8;
    private static final int[] ZONE_COLOR={0xff9a672d,0xff176d67,0xff596ba0};
    private static final int[] ZONE_TINT={0xfffff7e9,0xffedf6f0,0xfff0f2fa};
    private static final java.time.format.DateTimeFormatter CLOCK=java.time.format.DateTimeFormatter.ofPattern("HH:mm:ss",Locale.ROOT);
    private int source,intervalSource,tab;
    private boolean singleLater,startLater,endLater,sliderActive;
    private int sliderMinute;
    private String referenceSignature,renderedCities;
    private String sourceKey,intervalKey;
    private LocalDateTime single,start,end;
    private LinearLayout root,body,results,overlapBox,nav;
    private ScrollView scroll;
    private TextView dateValue,timeValue,sliderLabel;
    private final TextView[] liveTime=new TextView[3],liveMeta=new TextView[3];
    private Button singleDate,singleTime;
    private Instant copyInstant;
    private LocalDate copySourceDate;
    private boolean initialized,updatingSlider;
    private LocalDate sliderAnchor;
    private final Handler handler=new Handler(Looper.getMainLooper());
    private final Runnable ticker=new Runnable(){@Override public void run(){ updateLive(); handler.postDelayed(this,1000); }};

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        readState(state);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        buildRoot();
        renderedCities=ClockDirectory.encode(TimeEngine.selection());
        initialized=true;
    }
    private void readState(Bundle state) {
        SharedPreferences prefs=getSharedPreferences("tritime",MODE_PRIVATE);
        // A missing preference is a new install, not legacy position zero.
        int savedSingle=state==null?prefs.getInt("source",-1):state.getInt("source",-1);
        int savedInterval=state==null?prefs.getInt("intervalSource",-1):state.getInt("intervalSource",-1);
        sourceKey=TimeEngine.savedSourceCity(state==null?prefs.getString("sourceCity",null):state.getString("sourceCity"),savedSingle);
        intervalKey=TimeEngine.savedSourceCity(state==null?prefs.getString("intervalCity",null):state.getString("intervalCity"),savedInterval);
        source=TimeEngine.slotFor(sourceKey,savedSingle>=0&&savedSingle<3?savedSingle:TimeEngine.defaultSource());
        intervalSource=TimeEngine.slotFor(intervalKey,savedInterval>=0&&savedInterval<3?savedInterval:source);
        tab=clamp(state==null?prefs.getInt("tab",0):state.getInt("tab"),0,2);
        ZonedDateTime sourceNow=TimeEngine.at(Instant.now(),source).withSecond(0).withNano(0);
        ZonedDateTime intervalNow=TimeEngine.at(Instant.now(),intervalSource).withSecond(0).withNano(0);
        LocalDateTime now=sourceNow.toLocalDateTime();
        single=parse(state==null?prefs.getString("single",null):state.getString("single"),now);
        start=parse(state==null?prefs.getString("start",null):state.getString("start"),intervalNow.toLocalDateTime());
        end=parse(state==null?prefs.getString("end",null):state.getString("end"),TimeEngine.at(intervalNow.toInstant().plusSeconds(3600),intervalSource).toLocalDateTime());
        singleLater=state==null?prefs.getBoolean("singleLater",TimeEngine.laterOccurrence(sourceNow,source)):state.getBoolean("singleLater");
        startLater=state==null?prefs.getBoolean("startLater",TimeEngine.laterOccurrence(intervalNow,intervalSource)):state.getBoolean("startLater");
        endLater=state==null?prefs.getBoolean("endLater",TimeEngine.laterOccurrence(TimeEngine.at(intervalNow.toInstant().plusSeconds(3600),intervalSource),intervalSource)):state.getBoolean("endLater");
        sliderActive=state==null?prefs.getBoolean("sliderActive",false):state.getBoolean("sliderActive");
        sliderMinute=clamp(state==null?prefs.getInt("sliderMinute",720):state.getInt("sliderMinute",720),0,1440);
        if(sourceKey!=null&&!sourceKey.equals(TimeEngine.city(source).key))singleLater=false;
        if(intervalKey!=null&&!intervalKey.equals(TimeEngine.city(intervalSource).key))startLater=endLater=false;
        sourceKey=TimeEngine.city(source).key;
        intervalKey=TimeEngine.city(intervalSource).key;
        sliderAnchor=TimeEngine.today(source);
        if(sliderActive)single=TimeEngine.sliderWall(sliderAnchor,sliderMinute);
    }
    private LocalDateTime parse(String input,LocalDateTime fallback) {
        try { LocalDateTime dt=LocalDateTime.parse(input); TimeEngine.validateDate(dt.toLocalDate()); return dt; }
        catch(Exception ignored){return fallback;}
    }
    private void writeState(Bundle out) {
        out.putString("sourceCity",sourceKey);out.putString("intervalCity",intervalKey);
        out.putInt("source",source);out.putInt("intervalSource",intervalSource);out.putInt("tab",tab);
        out.putString("single",single.toString());out.putString("start",start.toString());out.putString("end",end.toString());
        out.putBoolean("singleLater",singleLater);out.putBoolean("startLater",startLater);out.putBoolean("endLater",endLater);
        out.putBoolean("sliderActive",sliderActive);out.putInt("sliderMinute",sliderMinute);
    }
    private void persist() {
        if(ClockDirectory.encode(TimeEngine.selection()).equals(renderedCities)){
            sourceKey=TimeEngine.city(source).key;
            intervalKey=TimeEngine.city(intervalSource).key;
        }
        getSharedPreferences("tritime",MODE_PRIVATE).edit().putString("sourceCity",sourceKey).putString("intervalCity",intervalKey).putInt("source",source).putInt("intervalSource",intervalSource)
            .putInt("tab",tab).putString("single",single.toString()).putString("start",start.toString()).putString("end",end.toString())
            .putBoolean("singleLater",singleLater).putBoolean("startLater",startLater).putBoolean("endLater",endLater)
            .putBoolean("sliderActive",sliderActive).putInt("sliderMinute",sliderMinute).apply();
    }
    @Override public void onSaveInstanceState(Bundle out){writeState(out);super.onSaveInstanceState(out);}
    @Override public void onResume(){
        super.onResume();
        if(!initialized)return;
        String order=ClockDirectory.encode(TimeEngine.selection());
        if(!order.equals(renderedCities)){
            source=TimeEngine.slotFor(sourceKey,source);
            intervalSource=TimeEngine.slotFor(intervalKey,intervalSource);
            if(!TimeEngine.city(source).key.equals(sourceKey))singleLater=false;
            if(!TimeEngine.city(intervalSource).key.equals(intervalKey))startLater=endLater=false;
            renderedCities=order;
            sliderAnchor=TimeEngine.today(source);
            if(sliderActive)single=TimeEngine.sliderWall(sliderAnchor,sliderMinute);
            rebuild(true);persist();
        }
        handler.removeCallbacks(ticker);handler.post(ticker);
    }
    @Override public void onPause(){handler.removeCallbacks(ticker);persist();super.onPause();}

    private void buildRoot() {
        root=column();root.setBackgroundColor(BG);
        root.setOnApplyWindowInsetsListener((view,insets)->{
            if(Build.VERSION.SDK_INT>=30){
                android.graphics.Insets bars=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
                view.setPadding(bars.left,bars.top,bars.right,bars.bottom);
            }else view.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());
            return insets;
        });
        setContentView(root);
        LinearLayout header=column();header.setPadding(dp(22),dp(16),dp(22),dp(8));
        LinearLayout brand=row();brand.setGravity(Gravity.CENTER_VERTICAL);
        LinearLayout identity=column();
        identity.addView(text("时区换算",21,INK,true));gap(identity,2);
        identity.addView(text("时序  ·  三地时间",11,MUTED,false));
        brand.addView(identity,new LinearLayout.LayoutParams(0,-2,1));
        Button edit=button("编辑城市",LIGHT,TEAL);
        fitAction(edit,12);
        edit.setOnClickListener(v->startActivity(new Intent(this,ClockCityActivity.class)));
        brand.addView(edit,new LinearLayout.LayoutParams(dp(76),dp(46)));
        Button home=button("工作台",LIGHT,TEAL);fitAction(home,12);
        home.setOnClickListener(v->{
            startActivity(new Intent(this,WorkspaceActivity.class).addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP));
            finish();
        });
        LinearLayout.LayoutParams homeSize=new LinearLayout.LayoutParams(dp(65),dp(46));homeSize.setMarginStart(dp(6));brand.addView(home,homeSize);
        header.addView(brand);root.addView(header);
        scroll=new ScrollView(this);scroll.setFillViewport(true);scroll.setClipToPadding(false);
        body=column();body.setPadding(dp(20),dp(4),dp(20),dp(24));scroll.addView(body);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        nav=row();nav.setPadding(dp(12),dp(8),dp(12),dp(8));nav.setBackgroundColor(PAPER);
        root.addView(nav);renderNav();rebuild(false);root.requestApplyInsets();
    }
    private void fitAction(Button b,int max){
        b.setMaxLines(1);b.setHorizontallyScrolling(false);
        b.setPadding(dp(4),dp(3),dp(4),dp(3));
        b.setAutoSizeTextTypeUniformWithConfiguration(9,max,1,TypedValue.COMPLEX_UNIT_SP);
    }
    private void renderNav(){
        nav.removeAllViews();String[] names={"时间换算","时间区间","常用对照"};
        for(int i=0;i<3;i++){
            final int index=i;Button b=button(names[i],i==tab?LIGHT:PAPER,i==tab?TEAL:MUTED);
            fitAction(b,13);
            b.setSelected(i==tab);b.setContentDescription(names[i]+(i==tab?"，已选择":""));
            LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,dp(52),1);p.setMargins(dp(3),0,dp(3),0);nav.addView(b,p);
            b.setOnClickListener(v->{if(tab!=index){tab=index;renderNav();rebuild(false);persist();}});
        }
    }
    private void rebuild(boolean preserveScroll){
        int oldY=preserveScroll?scroll.getScrollY():0;body.removeAllViews();
        livePanel();gap(body,22);
        if(tab==0)buildSingle();else if(tab==1)buildInterval();else buildReference();
        body.post(()->scroll.scrollTo(0,oldY));updateLive();
    }
    private void livePanel(){
        LinearLayout card=card(PAPER,16);card.setPadding(dp(16),dp(10),dp(16),dp(10));
        for(int i=0;i<3;i++){
            LinearLayout r=row();r.setGravity(Gravity.CENTER_VERTICAL);r.setPadding(0,dp(7),0,dp(7));
            ClockCity city=TimeEngine.city(i);
            String suffix=i==TimeEngine.systemSource()?"  本机":"";
            TextView label=text(city.label()+suffix,12,ZONE_COLOR[i],true);
            int labelWidth=dp(getResources().getConfiguration().screenWidthDp-72)*100/255;
            if(label.getPaint().measureText(label.getText().toString())>labelWidth)
                label.setText(city.name+suffix);
            label.setContentDescription(city.label()+suffix);
            final int slot=i;label.setMaxLines(2);label.setEllipsize(android.text.TextUtils.TruncateAt.END);
            r.setOnClickListener(v->startActivity(new Intent(this,ClockCityActivity.class).putExtra("slot",slot)));
            r.addView(label,new LinearLayout.LayoutParams(0,-2,1));
            LinearLayout right=column();right.setGravity(Gravity.END);
            liveTime[i]=text("",20,INK,true);liveTime[i].setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));liveTime[i].setFontFeatureSettings("tnum");
            liveMeta[i]=text("",10,MUTED,false);liveMeta[i].setMaxLines(2);liveMeta[i].setGravity(Gravity.END);
            liveTime[i].setGravity(Gravity.END|Gravity.CENTER_VERTICAL);
            liveTime[i].setMaxLines(1);
            liveTime[i].setAutoSizeTextTypeUniformWithConfiguration(11,20,1,TypedValue.COMPLEX_UNIT_SP);
            right.addView(liveTime[i],new LinearLayout.LayoutParams(-1,dp(32)));right.addView(liveMeta[i]);r.addView(right,new LinearLayout.LayoutParams(0,-2,1.55f));card.addView(r);
        }
        body.addView(card);
    }
    private void updateLive(){
        Instant now=Instant.now();
        for(int i=0;i<3;i++)if(liveTime[i]!=null){
            ZonedDateTime z=TimeEngine.at(now,i);liveTime[i].setText(CLOCK.format(z));
            liveMeta[i].setText(z.getMonthValue()+"月"+z.getDayOfMonth()+"日 "+TimeEngine.weekday(z.toLocalDate())+"  "+TimeEngine.utcOffset(z.getOffset()));
            liveTime[i].setContentDescription(TimeEngine.city(i).name+"当前时间 "+liveTime[i].getText());
        }
        LocalDate today=TimeEngine.today(source);
        if(sliderAnchor!=null && !today.equals(sliderAnchor)){
            sliderAnchor=today;
            if(sliderActive){single=TimeEngine.sliderWall(today,sliderMinute);singleLater=false;persist();}
            if(tab==0){rebuild(true);return;}
        }
        if(tab==2 && referenceSignature!=null && !referenceSignature.equals(todaySignature()))rebuild(true);
    }
    private void pageTitle(String title,String subtitle){body.addView(text(title,27,INK,true));gap(body,6);body.addView(text(subtitle,12,MUTED,false));gap(body,18);}
    private void buildSingle(){
        pageTitle("单点换算","选择任意一地的时间，三地同步换算。");
        body.addView(text("输入时区",12,MUTED,true));gap(body,7);
        body.addView(sourcePicker(source,index->{source=index;singleLater=false;sliderActive=false;sliderAnchor=TimeEngine.today(source);rebuild(true);persist();}));gap(body,12);
        LinearLayout inputs=row();singleDate=button("",PAPER,INK);singleTime=button("",PAPER,INK);
        singleDate.setOnClickListener(v->chooseDate(single,"换算日期",value->{single=value;singleLater=false;sliderActive=false;rebuild(true);persist();}));
        singleTime.setOnClickListener(v->chooseTime(single,"换算时间",value->{single=value;singleLater=false;sliderActive=false;rebuild(true);persist();}));
        addWeighted(inputs,singleDate,2,0,6);addWeighted(inputs,singleTime,1,6,0);body.addView(inputs);
        gap(body,10);Button now=button("使用当前时刻",LIGHT,TEAL);now.setOnClickListener(v->{ZonedDateTime current=TimeEngine.at(Instant.now(),source).withSecond(0).withNano(0);single=current.toLocalDateTime();singleLater=TimeEngine.laterOccurrence(current,source);sliderActive=false;rebuild(true);persist();});body.addView(now,new LinearLayout.LayoutParams(-1,dp(48)));
        overlapBox=column();body.addView(overlapBox);gap(body,18);
        results=column();body.addView(results);updateSingleResults();gap(body,16);
        Button copy=button("复制三地时间",TEAL,PAPER);copy.setOnClickListener(v->{if(copyInstant==null){toast("请先修正输入时间");return;}ClipboardManager clipboard=(ClipboardManager)getSystemService(CLIPBOARD_SERVICE);clipboard.setPrimaryClip(ClipData.newPlainText("时序 · 三地时间",TimeEngine.copyText(copyInstant,copySourceDate)));toast("已复制三地时间");});body.addView(copy,new LinearLayout.LayoutParams(-1,dp(50)));
        gap(body,20);buildSlider();gap(body,12);body.addView(text("采用各城市当日的时区规则。回拨期间可选择重复时刻的第一次或第二次。",11,MUTED,false));
    }
    private void updateSingleResults(){
        singleDate.setText("日期  "+TimeEngine.DATE.format(single));singleDate.setContentDescription("换算日期，"+TimeEngine.DATE.format(single));
        singleTime.setText("时间  "+TimeEngine.TIME.format(single));singleTime.setContentDescription("换算时间，"+TimeEngine.TIME.format(single));
        overlapBox.removeAllViews();
        if(TimeEngine.ambiguous(single,source))addOverlap(overlapBox,single,source,singleLater,"这个时间出现两次",later->{singleLater=later;updateSingleResults();persist();});
        results.removeAllViews();copyInstant=null;
        try{
            ZonedDateTime resolved=TimeEngine.resolve(single,source,singleLater);copyInstant=resolved.toInstant();copySourceDate=resolved.toLocalDate();
            String warning=TimeEngine.gapWarning(single,source);if(warning!=null){results.addView(warning(warning));gap(results,10);}
            for(int i=0;i<3;i++){
                ZonedDateTime z=TimeEngine.at(copyInstant,i);LinearLayout card=card(i==source?ZONE_TINT[i]:PAPER,16);
                LinearLayout top=row();top.setGravity(Gravity.CENTER_VERTICAL);
                TextView label=text(TimeEngine.city(i).label()+(i==source?"  输入":""),12,ZONE_COLOR[i],true);
                top.addView(label,new LinearLayout.LayoutParams(0,-2,1));top.addView(text(TimeEngine.dayDelta(copySourceDate,z.toLocalDate()),11,MUTED,false));card.addView(top);gap(card,5);
                LinearLayout line=row();line.setGravity(Gravity.CENTER_VERTICAL);TextView clock=text(TimeEngine.TIME.format(z),32,INK,true);clock.setFontFeatureSettings("tnum");line.addView(clock,new LinearLayout.LayoutParams(0,-2,1));
                TextView details=text(TimeEngine.DATE.format(z)+" "+TimeEngine.weekday(z.toLocalDate())+"\n"+TimeEngine.utcOffset(z.getOffset())+" · "+TimeEngine.season(z,i),11,MUTED,false);details.setGravity(Gravity.END);line.addView(details);card.addView(line);
                results.addView(card);if(i<2)gap(results,9);
            }
        }catch(IllegalArgumentException error){results.addView(message(error.getMessage(),true));}
    }
    private void buildSlider(){
        LinearLayout card=card(PAPER,16);card.addView(text("今日时间轴",16,INK,true));gap(card,4);
        LocalDate today=TimeEngine.today(source);sliderAnchor=today;
        sliderLabel=text("今天 "+TimeEngine.DATE.format(today)+" · "+TimeEngine.city(source).name,11,MUTED,false);card.addView(sliderLabel);
        SeekBar seek=new SeekBar(this);seek.setMax(1440);seek.setMinimumHeight(dp(48));seek.setProgressTintList(ColorStateList.valueOf(TEAL));seek.setThumbTintList(ColorStateList.valueOf(TEAL));
        int minute=single.toLocalDate().equals(today)?single.getHour()*60+single.getMinute():single.equals(today.plusDays(1).atStartOfDay())?1440:720;
        seek.setProgress(minute);seek.setContentDescription("今天的时间轴，00点到24点，每格1分钟");card.addView(seek,new LinearLayout.LayoutParams(-1,dp(48)));
        LinearLayout ticks=row();TextView a=text("00:00",11,MUTED,false),b=text("12:00",11,MUTED,false),c=text("24:00 次日",11,MUTED,false);a.setGravity(Gravity.START);b.setGravity(Gravity.CENTER);c.setGravity(Gravity.END);ticks.addView(a,new LinearLayout.LayoutParams(0,-2,1));ticks.addView(b,new LinearLayout.LayoutParams(0,-2,1));ticks.addView(c,new LinearLayout.LayoutParams(0,-2,1));card.addView(ticks);gap(card,8);
        LinearLayout step=row();Button minus=button("− 1 分钟",LIGHT,TEAL),plus=button("+ 1 分钟",LIGHT,TEAL);addWeighted(step,minus,1,0,5);addWeighted(step,plus,1,5,0);card.addView(step);
        minus.setOnClickListener(v->seek.setProgress(Math.max(0,seek.getProgress()-1)));plus.setOnClickListener(v->seek.setProgress(Math.min(1440,seek.getProgress()+1)));
        seek.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
            public void onProgressChanged(SeekBar bar,int progress,boolean fromUser){
                try{single=TimeEngine.sliderWall(TimeEngine.today(source),progress);singleLater=false;sliderActive=true;sliderMinute=progress;updateSingleResults();
                    sliderLabel.setText("今天 "+TimeEngine.DATE.format(TimeEngine.today(source))+" · "+(progress==1440?"24:00 = 次日 00:00":TimeEngine.TIME.format(single)));persist();
                }catch(IllegalArgumentException error){toast(error.getMessage());}
            }
            public void onStartTrackingTouch(SeekBar bar){}
            public void onStopTrackingTouch(SeekBar bar){}
        });
        body.addView(card);
    }
    private void buildInterval(){
        pageTitle("区间对比","同时查看真实经过时间与各地钟表跨度。");
        body.addView(text("区间输入时区",12,MUTED,true));gap(body,7);
        body.addView(sourcePicker(intervalSource,index->{intervalSource=index;startLater=false;endLater=false;rebuild(true);persist();}));gap(body,16);
        Button now=button("从现在开始 · 1 小时",LIGHT,TEAL);now.setOnClickListener(v->{ZonedDateTime current=TimeEngine.at(Instant.now(),intervalSource).withSecond(0).withNano(0);start=current.toLocalDateTime();end=TimeEngine.at(current.toInstant().plusSeconds(3600),intervalSource).toLocalDateTime();startLater=TimeEngine.laterOccurrence(current,intervalSource);endLater=TimeEngine.laterOccurrence(TimeEngine.at(current.toInstant().plusSeconds(3600),intervalSource),intervalSource);rebuild(true);persist();});body.addView(now,new LinearLayout.LayoutParams(-1,dp(48)));gap(body,12);
        endpoint("开始",true);gap(body,12);endpoint("结束",false);gap(body,18);
        try{
            ZonedDateTime s=TimeEngine.resolve(start,intervalSource,startLater),e=TimeEngine.resolve(end,intervalSource,endLater);
            String sw=TimeEngine.gapWarning(start,intervalSource),ew=TimeEngine.gapWarning(end,intervalSource);
            if(sw!=null){body.addView(warning("开始："+sw));gap(body,10);}if(ew!=null){body.addView(warning("结束："+ew));gap(body,10);}
            Duration duration=TimeEngine.elapsed(s,e);LinearLayout hero=card(TEAL,18);hero.addView(text("真实经过时间",12,0xffd7ebe4,true));gap(hero,7);hero.addView(text(TimeEngine.duration(duration),28,PAPER,true));gap(hero,6);hero.addView(text("以 UTC 时刻计算，不受夏令时跳变影响",11,0xffd7ebe4,false));body.addView(hero);gap(body,14);
            for(int i=0;i<3;i++){
                ZonedDateTime a=TimeEngine.at(s.toInstant(),i),b=TimeEngine.at(e.toInstant(),i);LinearLayout card=card(i==intervalSource?ZONE_TINT[i]:PAPER,16);
                card.addView(text(TimeEngine.city(i).label()+(i==intervalSource?"  输入":""),14,ZONE_COLOR[i],true));gap(card,10);
                card.addView(text("开始  "+TimeEngine.STAMP.format(a),15,INK,true));gap(card,5);card.addView(text("结束  "+TimeEngine.STAMP.format(b),15,INK,true));gap(card,10);
                card.addView(text("钟表跨度  "+TimeEngine.duration(TimeEngine.localElapsed(s.toInstant(),e.toInstant(),i)),12,INK,false));gap(card,4);
                String offsets=TimeEngine.utcOffset(a.getOffset())+(a.getOffset().equals(b.getOffset())?"":" → "+TimeEngine.utcOffset(b.getOffset()));
                card.addView(text(offsets+(a.getOffset().equals(b.getOffset())?" · 偏移未变化":" · 偏移发生变化"),11,MUTED,false));
                body.addView(card);gap(body,10);
            }
        }catch(IllegalArgumentException error){body.addView(message(error.getMessage(),true));}
        gap(body,8);body.addView(text("跨越夏令时切换时，钟表跨度可能与真实经过时间不同；开始与结束可分别选择重复时刻。",11,MUTED,false));
    }
    private void endpoint(String label,boolean isStart){
        LocalDateTime value=isStart?start:end;LinearLayout card=card(PAPER,16);card.addView(text(label+"时刻",13,INK,true));gap(card,8);
        LinearLayout inputs=row();Button date=button(TimeEngine.DATE.format(value),LIGHT,TEAL),time=button(TimeEngine.TIME.format(value),LIGHT,TEAL);
        date.setContentDescription(label+"日期，"+TimeEngine.DATE.format(value));time.setContentDescription(label+"时间，"+TimeEngine.TIME.format(value));
        date.setOnClickListener(v->chooseDate(value,label+"日期",newValue->{if(isStart){start=newValue;startLater=false;}else{end=newValue;endLater=false;}rebuild(true);persist();}));
        time.setOnClickListener(v->chooseTime(value,label+"时间",newValue->{if(isStart){start=newValue;startLater=false;}else{end=newValue;endLater=false;}rebuild(true);persist();}));
        addWeighted(inputs,date,2,0,5);addWeighted(inputs,time,1,5,0);card.addView(inputs);
        if(TimeEngine.ambiguous(value,intervalSource))addOverlap(card,value,intervalSource,isStart?startLater:endLater,label+"时间出现两次",later->{if(isStart)startLater=later;else endLater=later;rebuild(true);persist();});body.addView(card);
    }
    private void buildReference(){
        referenceSignature=todaySignature();
        pageTitle("常用对照",TimeEngine.isDefault()?"按各来源地的今天换算 11 组常用时刻。":"以"+TimeEngine.city(0).name+"今天的 11 个时刻为参照。");
        body.addView(message("日期以每一行的来源地为准。跨日用 +N / −N 天标出；点击任意行即可带入换算。",false));gap(body,16);
        for(int n=0;n<TimeEngine.REFERENCE_TIME.length;n++){
            final int zone=TimeEngine.referenceZone(n);LocalDate today=TimeEngine.today(zone);LocalDateTime wall=LocalDateTime.of(today,LocalTime.parse(TimeEngine.referenceTime(n)));
            LinearLayout card=card(PAPER,16);LinearLayout head=row();TextView label=text(TimeEngine.city(zone).name+" "+TimeEngine.referenceTime(n),16,ZONE_COLOR[zone],true);head.addView(label,new LinearLayout.LayoutParams(0,-2,1));head.addView(text(TimeEngine.DATE.format(today),11,MUTED,false));card.addView(head);gap(card,12);
            try{ZonedDateTime resolved=TimeEngine.resolve(wall,zone,false);LinearLayout times=row();
                for(int i=0;i<3;i++){ZonedDateTime z=TimeEngine.at(resolved.toInstant(),i);LinearLayout cell=column();cell.setPadding(dp(8),dp(9),dp(8),dp(9));cell.setBackground(round(i==zone?ZONE_TINT[i]:BG,10));
                    TextView cityName=text(TimeEngine.city(i).name,10,i==zone?ZONE_COLOR[i]:MUTED,i==zone);cityName.setMaxLines(1);cityName.setEllipsize(android.text.TextUtils.TruncateAt.END);cell.addView(cityName);gap(cell,4);TextView refTime=text(TimeEngine.TIME.format(z),21,INK,true);refTime.setMaxLines(1);refTime.setAutoSizeTextTypeUniformWithConfiguration(12,21,1,android.util.TypedValue.COMPLEX_UNIT_SP);cell.addView(refTime,new LinearLayout.LayoutParams(-1,dp(30)));gap(cell,3);cell.addView(text(TimeEngine.dayDelta(today,z.toLocalDate()),10,MUTED,false));LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,-2,1);p.setMargins(i==0?0:dp(4),0,i==2?0:dp(4),0);times.addView(cell,p);
                }card.addView(times);
            }catch(IllegalArgumentException error){card.addView(text(error.getMessage(),12,ERROR,false));}
            card.setMinimumHeight(dp(48));card.setFocusable(true);card.setClickable(true);card.setContentDescription("带入换算，"+TimeEngine.city(zone).name+"，"+TimeEngine.STAMP.format(wall));
            card.setOnClickListener(v->{source=zone;single=wall;singleLater=false;sliderActive=false;tab=0;renderNav();rebuild(false);persist();});body.addView(card);gap(body,11);
        }
        body.addView(text("按各地当天的时区规则计算，跨日差以参照城市为准。",11,MUTED,false));
    }
    private void addOverlap(LinearLayout parent,LocalDateTime wall,int zone,boolean later,String title,BoolChange change){
        gap(parent,12);LinearLayout notice=card(0xfffff5df,12);notice.addView(text(title+" · 时钟回拨",12,0xff795424,true));gap(notice,5);notice.addView(text("请按当时的 UTC 偏移选择实际发生的那一次。",11,0xff795424,false));gap(notice,8);
        List<ZoneOffset> offsets=TimeEngine.offsets(wall,zone);LinearLayout choices=row();
        Button first=button("第一次\n"+TimeEngine.utcOffset(offsets.get(0)),later?PAPER:TEAL,later?TEAL:PAPER);
        Button second=button("第二次\n"+TimeEngine.utcOffset(offsets.get(offsets.size()-1)),later?TEAL:PAPER,later?PAPER:TEAL);
        addWeighted(choices,first,1,0,4);addWeighted(choices,second,1,4,0);first.setSelected(!later);second.setSelected(later);first.setOnClickListener(v->change.set(false));second.setOnClickListener(v->change.set(true));notice.addView(choices);parent.addView(notice);
    }
    private LinearLayout sourcePicker(int selected,IntChange change){
        LinearLayout picker=row();for(int i=0;i<3;i++){final int index=i;Button b=button(TimeEngine.city(i).name,i==selected?TEAL:PAPER,i==selected?PAPER:INK);b.setMaxLines(1);b.setHorizontallyScrolling(false);b.setAutoSizeTextTypeUniformWithConfiguration(10,14,1,android.util.TypedValue.COMPLEX_UNIT_SP);b.setEllipsize(android.text.TextUtils.TruncateAt.END);b.setSelected(i==selected);b.setContentDescription("输入时区："+TimeEngine.city(i).name+(i==selected?"，已选择":""));LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,dp(48),1);p.setMargins(i==0?0:dp(4),0,i==2?0:dp(4),0);picker.addView(b,p);b.setOnClickListener(v->change.set(index));}return picker;
    }
    private void chooseDate(LocalDateTime value,String title,DateTimeChange change){
        DatePickerDialog dialog=new DatePickerDialog(this,(picker,year,month,day)->change.set(LocalDateTime.of(LocalDate.of(year,month+1,day),value.toLocalTime())),value.getYear(),value.getMonthValue()-1,value.getDayOfMonth());
        dialog.setTitle(title);dialog.getDatePicker().setMinDate(LocalDate.of(1970,1,1).atStartOfDay(java.time.ZoneId.systemDefault()).toInstant().toEpochMilli());dialog.getDatePicker().setMaxDate(LocalDate.of(2100,12,31).atTime(23,59).atZone(java.time.ZoneId.systemDefault()).toInstant().toEpochMilli());dialog.show();
    }
    private void chooseTime(LocalDateTime value,String title,DateTimeChange change){TimePickerDialog dialog=new TimePickerDialog(this,(picker,hour,minute)->change.set(value.withHour(hour).withMinute(minute).withSecond(0).withNano(0)),value.getHour(),value.getMinute(),true);dialog.setTitle(title);dialog.show();}
    private LinearLayout message(String message,boolean error){LinearLayout box=card(error?ERROR_BG:LIGHT,14);TextView content=text(message,12,error?ERROR:TEAL,false);content.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);box.addView(content);return box;}
    private LinearLayout warning(String message){LinearLayout box=card(0xfffff5df,14);TextView content=text(message,12,0xff795424,false);content.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);box.addView(content);return box;}
    private LinearLayout row(){LinearLayout view=new LinearLayout(this);view.setOrientation(LinearLayout.HORIZONTAL);return view;}
    private LinearLayout column(){LinearLayout view=new LinearLayout(this);view.setOrientation(LinearLayout.VERTICAL);return view;}
    private LinearLayout card(int color,int radius){LinearLayout view=column();view.setPadding(dp(16),dp(14),dp(16),dp(14));view.setBackground(round(color,radius));view.setLayoutParams(new LinearLayout.LayoutParams(-1,-2));return view;}
    private GradientDrawable round(int color,int radius){GradientDrawable bg=new GradientDrawable();bg.setColor(color);bg.setCornerRadius(dp(radius));if(color==PAPER)bg.setStroke(dp(1),BORDER);return bg;}
    private TextView text(String value,int size,int color,boolean bold){TextView view=new TextView(this);view.setText(value);view.setTextSize(size);view.setTextColor(color);view.setIncludeFontPadding(false);view.setLineSpacing(dp(3),1);if(bold)view.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));return view;}
    private Button button(String value,int bg,int fg){Button b=new Button(this);b.setText(value);b.setTextSize(13);b.setAllCaps(false);b.setTextColor(fg);b.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));b.setBackground(round(bg,12));b.setBackgroundTintList(null);b.setMinHeight(dp(48));b.setMinimumHeight(dp(48));b.setMinWidth(0);b.setMinimumWidth(0);b.setPadding(dp(9),dp(8),dp(9),dp(8));b.setStateListAnimator(null);return b;}
    private void addWeighted(LinearLayout parent,View child,int weight,int left,int right){LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,-2,weight);p.setMargins(dp(left),0,dp(right),0);parent.addView(child,p);}
    private void gap(LinearLayout parent,int height){View gap=new View(this);gap.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);parent.addView(gap,new LinearLayout.LayoutParams(1,dp(height)));}
    private int dp(int value){return Math.round(value*getResources().getDisplayMetrics().density);}
    private int clamp(int value,int min,int max){return Math.max(min,Math.min(max,value));}
    private String todaySignature(){return TimeEngine.today(0)+"/"+TimeEngine.today(1)+"/"+TimeEngine.today(2);}
    private void toast(String message){Toast.makeText(this,message,Toast.LENGTH_SHORT).show();}
    private interface IntChange{void set(int value);}
    private interface BoolChange{void set(boolean value);}
    private interface DateTimeChange{void set(LocalDateTime value);}
}
