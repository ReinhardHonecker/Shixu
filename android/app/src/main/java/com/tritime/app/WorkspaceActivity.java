package com.tritime.app;

import android.Manifest;
import android.app.Activity;
import android.app.AlertDialog;
import android.app.DatePickerDialog;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;
import android.view.Gravity;
import android.text.TextUtils;
import android.util.TypedValue;
import java.time.Instant;
import android.view.View;
import android.view.WindowInsets;
import android.widget.Button;
import android.widget.CheckBox;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.ScrollView;
import android.widget.Spinner;
import android.widget.ArrayAdapter;
import android.widget.TextView;
import android.widget.Toast;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.time.LocalDate;
import java.time.YearMonth;
import java.time.ZonedDateTime;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.Locale;
import java.util.UUID;

/** Offline mobile workspace. The original conversion activity and clock widgets remain available. */
public final class WorkspaceActivity extends Activity {
    private static final int BG=0xfff7f7f2,PAPER=0xffffffff,INK=0xff183934,MUTED=0xff61726c,TEAL=0xff176d67,LIGHT=0xffe7f1eb;
    private static final int IMPORT=710,EXPORT=711;
    private static final DateTimeFormatter CLOCK=DateTimeFormatter.ofPattern("HH:mm:ss",Locale.ROOT);
    private static final DateTimeFormatter DAY=DateTimeFormatter.ofPattern("M/d",Locale.ROOT);
    private static final int[] CITY_COLORS={0xff925e26,TEAL,0xff52689e};
    private static final DateTimeFormatter DATE=DateTimeFormatter.ofPattern("M月d日 E",Locale.SIMPLIFIED_CHINESE);
    private WorkspaceStore store;
    private FocusController focus;
    private LinearLayout body,nav;
    private ScrollView scroll;
    private TextView focusWarning,dateTitle,focusNumber,focusSummary,focusNext;
    private Button focusToggle;
    private ProgressBar focusProgress;
    private final TextView[] clocks=new TextView[3],clockMeta=new TextView[3];
    private DayTimelineView timeline;
    private LocalDate selected;
    private YearMonth month;
    private String page="today";
    private final Handler handler=new Handler(Looper.getMainLooper());
    private boolean resumed;
    private int lastFocusStage=-1,lastFocusStatus=-1,lastTimelineMinute=-1;
    private LocalDate lastToday;
    private final Runnable ticker=new Runnable(){public void run(){updateLive();if(resumed)handler.postDelayed(this,1000);}};

    @Override public void onCreate(Bundle state){
        super.onCreate(state);store=new WorkspaceStore(this);focus=FocusController.get(this);
        selected=today();lastToday=selected;if(state!=null){page=state.getString("page","today");selected=safeDate(state.getString("date"),selected);}else readIntent(getIntent());month=YearMonth.from(selected);
        if(state!=null){
            String saved=state.getString("visibleMonth");
            if(saved!=null)month=YearMonth.parse(saved);
        }
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        build();
    }
    private static LocalDate today(){return LocalDate.now(TimeEngine.BEIJING);}
    private static LocalDate safeDate(String value,LocalDate fallback){try{return PlannerData.validDate(LocalDate.parse(value));}catch(Exception ignored){return fallback;}}
    private void readIntent(Intent intent){if(intent==null)return;String requested=intent.getStringExtra("page");if("today".equals(requested)||"calendar".equals(requested)||"focus".equals(requested))page=requested;selected="today".equals(requested)&&!intent.hasExtra("date")?today():safeDate(intent.getStringExtra("date"),selected);}
    @Override protected void onNewIntent(Intent intent){super.onNewIntent(intent);setIntent(intent);readIntent(intent);month=YearMonth.from(selected);render();}
    @Override protected void onSaveInstanceState(Bundle out){out.putString("visibleMonth",month.toString());out.putString("page",page);out.putString("date",selected.toString());super.onSaveInstanceState(out);}
    @Override protected void onResume(){super.onResume();resumed=true;focus.refresh();render();handler.removeCallbacks(ticker);handler.post(ticker);}
    @Override protected void onPause(){resumed=false;handler.removeCallbacks(ticker);super.onPause();}
    @Override protected void onDestroy(){handler.removeCallbacks(ticker);if(store!=null)store.close();super.onDestroy();}
    private void editCity(int index){startActivity(new Intent(this,ClockCityActivity.class).putExtra("slot",index));}
    private void build(){
        LinearLayout root=column();root.setBackgroundColor(BG);root.setOnApplyWindowInsetsListener((view,insets)->{if(Build.VERSION.SDK_INT>=30){android.graphics.Insets bars=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());view.setPadding(bars.left,bars.top,bars.right,bars.bottom);}else view.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());return insets;});setContentView(root);
        LinearLayout header=row();
        header.setPadding(dp(18),dp(shortWide()?2:10),dp(14),dp(shortWide()?2:6));
        LinearLayout brand=column();
        brand.addView(text("时序",shortWide()?18:25,INK,true));
        dateTitle=text("",11,MUTED,false);
        dateTitle.setSingleLine(true);
        dateTitle.setEllipsize(TextUtils.TruncateAt.END);
        if(!shortWide())brand.addView(dateTitle);
        header.addView(brand,new LinearLayout.LayoutParams(0,-2,1));
        Button cities=button("编辑城市",false);
        fit(cities,9,12);cities.setOnClickListener(v->editCity(0));
        header.addView(cities,new LinearLayout.LayoutParams(dp(78),dp(44)));
        Button widgets=button("桌面组件",false);
        fit(widgets,9,12);widgets.setOnClickListener(v->startActivity(new Intent(this,WidgetGalleryActivity.class)));
        LinearLayout.LayoutParams widgetSize=new LinearLayout.LayoutParams(dp(78),dp(44));widgetSize.setMarginStart(dp(6));
        header.addView(widgets,widgetSize);root.addView(header);
        scroll=new ScrollView(this);scroll.setFillViewport(true);scroll.setNestedScrollingEnabled(true);
        body=column();body.setPadding(dp(16),dp(shortWide()?3:10),dp(16),dp(22));
        scroll.addView(body);root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        nav=row();nav.setBackgroundColor(PAPER);nav.setPadding(dp(10),dp(shortWide()?1:7),dp(10),dp(shortWide()?1:7));root.addView(nav);root.requestApplyInsets();
    }
    private void render(){
        if(body==null)return;body.removeAllViews();focusNumber=null;focusSummary=null;focusNext=null;focusToggle=null;focusProgress=null;focusWarning=null;timeline=null;
        for(int i=0;i<clocks.length;i++){clocks[i]=null;clockMeta[i]=null;}
        String heading=DATE.format(today())+" · 北京时间";
        dateTitle.setText(dateTitle.getPaint().measureText(heading)>dp(getResources().getConfiguration().screenWidthDp-198)?"北京时间":heading);
        dateTitle.setContentDescription(heading);
        nav.removeAllViews();String[] titles={"今日","日历","专注","换算"};String[] keys={"today","calendar","focus","convert"};
        for(int i=0;i<titles.length;i++){final String key=keys[i];Button tab=button(titles[i],key.equals(page));if(!key.equals(page)){tab.setBackgroundColor(PAPER);tab.setTextColor(MUTED);}tab.setSelected(key.equals(page));tab.setContentDescription("打开"+titles[i]);tab.setOnClickListener(v->{if("convert".equals(key)){startActivity(new Intent(this,MainActivity.class));return;}page=key;render();scroll.scrollTo(0,0);});LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(0,dp(46),1);params.setMargins(dp(3),0,dp(3),0);nav.addView(tab,params);}
        if(!CityPreferences.warning().isEmpty()){body.addView(text(CityPreferences.warning(),12,0xff943e23,false));gap(body,8);}
        if("focus".equals(page))focusPage();else if("calendar".equals(page))calendarPage();else todayPage();updateLive();
    }
    private void worldClocks(){
        LinearLayout card=card(),line=row();
        card.setPadding(dp(8),dp(15),dp(8),dp(15));
        for(int i=0;i<3;i++){
            final int slot=i;
            ClockCity city=TimeEngine.city(i);
            if(i>0){View divider=new View(this);divider.setBackgroundColor(0xffe2eae5);line.addView(divider,new LinearLayout.LayoutParams(dp(1),dp(54)));}
            LinearLayout place=column();
            place.setPadding(dp(5),0,dp(5),0);place.setGravity(Gravity.CENTER);
            TextView title=text(city.name,13,CITY_COLORS[i],true);
            fit(title,10,14);place.addView(title,new LinearLayout.LayoutParams(-1,dp(20)));
            clocks[i]=text("",20,INK,true);
            clocks[i].setTypeface(Typeface.create("sans-serif",Typeface.BOLD));
            clocks[i].setFontFeatureSettings("tnum");
            fit(clocks[i],11,24);place.addView(clocks[i],new LinearLayout.LayoutParams(-1,dp(33)));
            clockMeta[i]=text("",11,MUTED,false);
            fit(clockMeta[i],9,12);place.addView(clockMeta[i],new LinearLayout.LayoutParams(-1,dp(18)));
            place.setContentDescription("更换时钟 "+(i+1)+"，"+city.label());
            place.setFocusable(true);place.setOnClickListener(view->editCity(slot));
            line.addView(place,new LinearLayout.LayoutParams(0,-2,1));
        }
        card.addView(line);body.addView(card);gap(body,12);
    }
    private void fit(TextView view,int min,int max){
        view.setGravity(Gravity.CENTER);view.setMaxLines(1);view.setHorizontallyScrolling(false);
        view.setEllipsize(TextUtils.TruncateAt.END);view.setAutoSizeTextTypeUniformWithConfiguration(min,max,1,TypedValue.COMPLEX_UNIT_SP);
    }
    private void buttonPair(LinearLayout line,Button left,Button right){
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,dp(46),1);p.setMarginEnd(dp(8));
        line.addView(left,p);line.addView(right,new LinearLayout.LayoutParams(0,dp(46),1));
    }
    private void dayHeader(){
        LinearLayout line=row();Button previous=button("‹",false),date=button(DATE.format(selected),false),next=button("›",false),now=button("今天",false);
        previous.setEnabled(selected.isAfter(LocalDate.of(1900,1,1)));next.setEnabled(selected.isBefore(LocalDate.of(2100,12,31)));previous.setContentDescription("上一日");next.setContentDescription("下一日");previous.setOnClickListener(v->{selected=selected.minusDays(1);month=YearMonth.from(selected);render();});next.setOnClickListener(v->{selected=selected.plusDays(1);month=YearMonth.from(selected);render();});date.setOnClickListener(v->pickDate(selected,chosen->{selected=chosen;month=YearMonth.from(selected);render();}));now.setOnClickListener(v->{selected=today();month=YearMonth.from(selected);render();});
        previous.setTextSize(23);next.setTextSize(23);
        previous.setBackgroundColor(BG);next.setBackgroundColor(BG);date.setBackgroundColor(BG);date.setTextColor(INK);
        date.setTypeface(Typeface.create("sans-serif",Typeface.BOLD));fit(date,12,18);
        line.addView(previous,new LinearLayout.LayoutParams(dp(40),dp(44)));line.addView(date,new LinearLayout.LayoutParams(0,dp(44),1));
        line.addView(next,new LinearLayout.LayoutParams(dp(40),dp(44)));line.addView(now,new LinearLayout.LayoutParams(dp(62),dp(42)));
        body.addView(line);gap(body,10);
    }
    private void todayPage(){
        worldClocks();dayHeader();List<PlannerData.Agenda> agenda=store.agenda(selected);
        LinearLayout actions=row();Button addCourse=button("添加课程",false),addTask=button("添加事项",true);addCourse.setOnClickListener(v->editCourse(null));addTask.setOnClickListener(v->editTask(null));buttonPair(actions,addCourse,addTask);body.addView(actions);gap(body,12);
        LinearLayout summary=card();summary.addView(text("当日安排",18,INK,true));if(agenda.isEmpty()){gap(summary,10);summary.addView(text("这一天还没有安排\n添加课程、待办，或从日历页导入电脑上的日程。",13,MUTED,false));}else for(PlannerData.Agenda item:agenda)agendaRow(summary,item);body.addView(summary);gap(body,12);
        if(agenda.isEmpty())miniFocus();
        LinearLayout timelineCard=card();timelineCard.addView(text("一日时间条 · 00:00—24:00",16,INK,true));timelineCard.addView(text("北京时间 · 上下滑动时间条，点击时段编辑",11,MUTED,false));gap(timelineCard,10);
        ScrollView timeScroll=new ScrollView(this);timeScroll.setNestedScrollingEnabled(true);timeline=new DayTimelineView(this);timeline.setItems(selected,agenda,this::openAgenda);timeScroll.addView(timeline,new ScrollView.LayoutParams(-1,-2));timelineCard.addView(timeScroll,new LinearLayout.LayoutParams(-1,dp(320)));body.addView(timelineCard);
        ZonedDateTime beijingNow=ZonedDateTime.now(TimeEngine.BEIJING);int first=selected.equals(today())?Math.max(0,beijingNow.getHour()*60+beijingNow.getMinute()-90):8*60;for(PlannerData.Agenda item:agenda)if(item.startMinute>=0){first=Math.max(0,item.startMinute-30);break;}final int offset=first;timeScroll.post(()->timeScroll.scrollTo(0,dp(offset*52/60)));gap(body,12);if(!agenda.isEmpty())miniFocus();
    }
    private void agendaRow(LinearLayout parent,PlannerData.Agenda item){
        gap(parent,9);LinearLayout line=row();LinearLayout copy=column();TextView title=text((item.completed?"✓ ":item.important?"● ":"")+item.title,15,INK,true);copy.addView(title);String detail=item.startMinute>=0?DayTimelineView.time(item.startMinute)+"—"+DayTimelineView.time(item.endMinute)+(item.location==null||item.location.trim().isEmpty()?"":" · "+item.location):"日期事项"+(item.notes==null||item.notes.trim().isEmpty()?"":" · "+item.notes);copy.addView(text(detail,12,MUTED,false));copy.setPadding(0,dp(4),dp(8),dp(4));copy.setOnClickListener(v->openAgenda(item));line.addView(copy,new LinearLayout.LayoutParams(0,-2,1));if(!item.course){CheckBox done=new CheckBox(this);done.setChecked(item.completed);done.setContentDescription("完成 "+item.title);done.setOnCheckedChangeListener((v,checked)->{try{
                PlannerData.Task task=store.task(item.id);
                if(task!=null){task.completed=checked;store.saveTask(task);}
                changed();
            }catch(RuntimeException failure){render();error(failure);}});line.addView(done);}parent.addView(line);
    }
    private void openAgenda(PlannerData.Agenda item){if(item.course){PlannerData.Course course=store.course(item.id);if(course!=null)editCourse(course);}
        else{PlannerData.Task task=store.task(item.id);if(task!=null)editTask(task);}}
    private void moveMonth(int step){
        month=month.plusMonths(step);
        selected=month.atDay(Math.min(selected.getDayOfMonth(),month.lengthOfMonth()));
        render();
    }
    private void calendarPage(){
        LinearLayout monthCard=card();LinearLayout bar=row();Button previous=button("‹",false),next=button("›",false);TextView title=text(month.getYear()+"年 "+month.getMonthValue()+"月",21,INK,true);title.setGravity(Gravity.CENTER);title.setOnClickListener(v->{selected=today();month=YearMonth.from(selected);render();});title.setContentDescription("回到今天");previous.setEnabled(month.isAfter(YearMonth.of(1900,1)));next.setEnabled(month.isBefore(YearMonth.of(2100,12)));previous.setOnClickListener(v->moveMonth(-1));next.setOnClickListener(v->moveMonth(1));bar.addView(previous,new LinearLayout.LayoutParams(dp(46),dp(44)));bar.addView(title,new LinearLayout.LayoutParams(0,dp(44),1));bar.addView(next,new LinearLayout.LayoutParams(dp(46),dp(44)));monthCard.addView(bar);gap(monthCard,10);
        LinearLayout week=row();for(String name:new String[]{"一","二","三","四","五","六","日"}){TextView label=text(name,12,MUTED,true);label.setGravity(Gravity.CENTER);week.addView(label,new LinearLayout.LayoutParams(0,dp(28),1));}monthCard.addView(week);
        List<PlannerData.Course> monthCourses=store.getCourses();LocalDate first=month.atDay(1);LocalDate grid=first.minusDays(first.getDayOfWeek().getValue()-1);java.util.Set<LocalDate> marked=store.markedDays(monthCourses,grid,42);
        LocalDate currentDay=today();
        for(int r=0;r<6;r++){LinearLayout days=row();for(int c=0;c<7;c++){LocalDate day=grid.plusDays(r*7L+c);boolean supported=day.getYear()>=1900&&day.getYear()<=2100;boolean has=supported&&marked.contains(day);Button value=button(day.getDayOfMonth()+(has?"·":""),day.equals(selected));value.setEnabled(supported);value.setTextSize(13);value.setPadding(0,0,0,0);if(!day.equals(selected)){value.setBackgroundColor(PAPER);value.setTextColor(has?TEAL:INK);if(day.equals(currentDay)){GradientDrawable outline=new GradientDrawable();outline.setColor(0xffe4f3eb);outline.setCornerRadius(dp(12));value.setBackground(outline);}}if(!YearMonth.from(day).equals(month))value.setAlpha(.42f);value.setContentDescription(day+(has?" 有安排":""));value.setOnClickListener(v->{selected=day;month=YearMonth.from(day);render();});days.addView(value,new LinearLayout.LayoutParams(0,dp(42),1));}monthCard.addView(days);}body.addView(monthCard);gap(body,12);
        LinearLayout selectedCard=card();selectedCard.addView(text(DATE.format(selected)+" · 北京时间",17,INK,true));List<PlannerData.Agenda> items=store.agenda(selected);if(items.isEmpty()){gap(selectedCard,10);selectedCard.addView(text("暂无安排",13,MUTED,false));}else for(PlannerData.Agenda item:items)agendaRow(selectedCard,item);body.addView(selectedCard);gap(body,12);
        LinearLayout add=row();Button course=button("添加课程",false),task=button("添加事项",true);course.setOnClickListener(v->editCourse(null));task.setOnClickListener(v->editTask(null));buttonPair(add,course,task);body.addView(add);gap(body,12);
        LinearLayout files=card();files.addView(text("日程资料",17,INK,true));files.addView(text("合并前可预览，冲突保留本机记录。导出包含备注，省略课程文件夹路径。",12,MUTED,false));Button importButton=button("导入电脑日程 XML",false),exportButton=button("导出日程 XML",false),allCourses=button("管理全部课程（"+monthCourses.size()+"）",false);importButton.setOnClickListener(v->{Intent request=new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*");request.putExtra(Intent.EXTRA_MIME_TYPES,new String[]{"application/xml","text/xml","text/plain","application/octet-stream"});startActivityForResult(request,IMPORT);});exportButton.setOnClickListener(v->{Intent request=new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("application/xml").putExtra(Intent.EXTRA_TITLE,"Shixu-Agenda.xml");startActivityForResult(request,EXPORT);});allCourses.setOnClickListener(v->courseList());gap(files,12);files.addView(importButton);gap(files,7);files.addView(exportButton);gap(files,7);files.addView(allCourses);body.addView(files);
    }
    private void courseList(){List<PlannerData.Course> courses=store.getCourses();if(courses.isEmpty()){Toast.makeText(this,"还没有课程",Toast.LENGTH_SHORT).show();return;}String[] names=new String[courses.size()];for(int i=0;i<names.length;i++){PlannerData.Course c=courses.get(i);names[i]=c.title+" · 周"+"一二三四五六日".charAt(c.weekday-1)+" "+DayTimelineView.time(c.startMinute);}new AlertDialog.Builder(this).setTitle("全部课程").setItems(names,(dialog,index)->editCourse(courses.get(index))).setNegativeButton("返回",null).show();}
    private void miniFocus(){LinearLayout card=card();card.addView(text("番茄专注",17,INK,true));bindFocus(card,false);Button details=button("计划与专注设置",false);details.setOnClickListener(v->{page="focus";render();scroll.scrollTo(0,0);});gap(card,8);card.addView(details);body.addView(card);gap(body,12);}
    private void focusPage(){
        LinearLayout card=card();
        if(shortWide()){
            card.setPadding(dp(16),dp(5),dp(16),dp(5));
        }else{
            card.addView(text("番茄专注",23,INK,true));gap(card,16);
        }
        bindFocus(card,true);body.addView(card);gap(body,12);
        LinearLayout settings=card();settings.addView(text("专注计划",18,INK,true));settings.addView(text("总时长包含休息，可自动生成分段。修改计划会重置当前进度。",12,MUTED,false));Button plan=button("编辑总时长、专注与休息",false);plan.setOnClickListener(v->editPlan());gap(settings,10);settings.addView(plan);gap(settings,12);
        CheckBox reminder=new CheckBox(this);
        reminder.setText("增强本地到点提醒");
        reminder.setTextSize(14);reminder.setTextColor(INK);
        reminder.setChecked(focus.enhancedReminderEnabled());
        reminder.setOnClickListener(view->{
            boolean enable=reminder.isChecked();
            try{
                focus.setEnhancedReminder(enable);
                render();
                if(enable)requestReminderPermission();
            }catch(IllegalStateException failure){
                reminder.setChecked(focus.enhancedReminderEnabled());error(failure);
            }
        });
        settings.addView(reminder);
        addReminderStatus(settings);
        body.addView(settings);
    }
    private void addReminderStatus(LinearLayout settings){
        boolean enabled=focus.enhancedReminderEnabled();
        boolean notices=focus.notificationsEnabled();
        boolean exact=focus.canScheduleExact();
        String status=!enabled?"到点提醒已关闭":!notices?"通知未开启，暂时无法显示到点提醒":
            exact?"通知已开启 · 可使用精确闹钟":"通知已开启 · 普通提醒可能延迟";
        TextView info=text(status,14,enabled&&(!notices||!exact)?0xff925e26:TEAL,true);
        info.setPadding(dp(4),dp(4),dp(4),dp(4));
        settings.addView(info);
        String detail=!enabled?"熄屏时继续计时，设备重启后暂停。开启提醒后可在本机收到阶段通知。":
            !notices?"请允许时序发送通知，并检查「番茄钟阶段提醒」通知类别。":
            exact?"授权后自动安排下一次提醒。省电模式和短休息间隔仍可能影响到达时间。":
            "可以继续计时。打开精确闹钟后会自动更新当前阶段的提醒。";
        settings.addView(text(detail,12,MUTED,false));
        if(enabled&&(!notices||!exact)){
            Button open=button(!notices?"检查通知设置":"允许精确闹钟",false);
            open.setOnClickListener(v->{
                if(!focus.notificationsEnabled())openNotificationSettings();
                else requestExactPermission();
            });
            gap(settings,8);settings.addView(open);
        }
        if(enabled&&Build.VERSION.SDK_INT>=31){
            gap(settings,8);
            settings.addView(text("撤销闹钟权限会中断后台提醒。请重新打开时序，恢复当前阶段的计时和提醒。",12,MUTED,false));
        }
    }
    private void openNotificationSettings(){
        try{
            startActivity(new Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS)
                .putExtra(Settings.EXTRA_APP_PACKAGE,getPackageName()));
        }catch(android.content.ActivityNotFoundException|SecurityException failure){
            Toast.makeText(this,"请在系统设置里打开时序的通知。",Toast.LENGTH_LONG).show();
        }
    }
    private boolean shortWide(){
        android.content.res.Configuration c=getResources().getConfiguration();
        return c.screenWidthDp>=490 && c.screenHeightDp<480;
    }
    private void bindFocus(LinearLayout card,boolean full){
        boolean compact=full&&shortWide();
        LinearLayout stats=compact?column():card;
        focusNumber=text("25:00",full?58:38,INK,true);
        focusNumber.setFontFeatureSettings("tnum");
        fit(focusNumber,16,full?58:38);
        focusSummary=text("",14,TEAL,true);focusSummary.setGravity(Gravity.CENTER);
        focusNext=text("",12,MUTED,false);focusNext.setGravity(Gravity.CENTER);
        if(compact){
            LinearLayout clock=row();
            clock.addView(focusNumber,new LinearLayout.LayoutParams(0,dp(63),1));
            TextView heading=text("番茄专注",15,INK,true);heading.setGravity(Gravity.CENTER);stats.addView(heading);
            stats.setGravity(Gravity.CENTER);
            stats.setPadding(dp(10),0,0,0);
            clock.addView(stats,new LinearLayout.LayoutParams(0,-2,1));
            card.addView(clock);
            focusNext.setMaxLines(1);focusNext.setEllipsize(TextUtils.TruncateAt.END);
            fit(focusSummary,10,14);
        }else card.addView(focusNumber,new LinearLayout.LayoutParams(-1,dp(full?78:54)));
        stats.addView(focusSummary);stats.addView(focusNext);
        gap(card,compact?3:12);
        focusProgress=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);
        focusProgress.setMax(1000);
        card.addView(focusProgress,new LinearLayout.LayoutParams(-1,dp(5)));gap(card,compact?5:12);
        LinearLayout actions=row();
        focusToggle=button("开始",true);
        focusToggle.setEnabled(!focus.needsRecovery());
        focusToggle.setOnClickListener(v->control(focus::toggle));
        actions.addView(focusToggle,new LinearLayout.LayoutParams(0,dp(48),1));
        if(full){
            Button skip=button("下一段",false),reset=button("重置",false);
            skip.setEnabled(!focus.needsRecovery());reset.setEnabled(!focus.needsRecovery());
            skip.setOnClickListener(v->control(focus::skip));
            reset.setOnClickListener(v->new AlertDialog.Builder(this).setTitle("重置这次专注？")
                .setMessage("课程、事项和专注计划会保留。").setNegativeButton("取消",null)
                .setPositiveButton("重置",(d,w)->control(focus::reset)).show());
            for(Button action:new Button[]{skip,reset}){
                LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,dp(48),1);
                p.setMarginStart(dp(7));actions.addView(action,p);
            }
        }
        card.addView(actions);
        focusWarning=text("",13,0xff943e23,false);
        focusWarning.setPadding(0,dp(8),0,0);
        card.addView(focusWarning);
    }
    private void control(Runnable operation){
        try{operation.run();}catch(IllegalStateException failure){error(failure);}
        updateLive();
    }
    private static void updateLabel(TextView label,String value){
        if(!value.contentEquals(label.getText()))label.setText(value);
    }
    private void updateLive(){
        LocalDate nowDay=today();if(lastToday!=null&&!lastToday.equals(nowDay)){if(selected.equals(lastToday)){selected=nowDay;month=YearMonth.from(selected);}lastToday=nowDay;render();return;}
        Instant instant=Instant.now();
        for(int i=0;i<3;i++)if(clocks[i]!=null){
            ZonedDateTime local=TimeEngine.at(instant,i);
            clocks[i].setText(CLOCK.format(local));
            long days=local.toLocalDate().toEpochDay()-nowDay.toEpochDay();
            String suffix=days==0?TimeEngine.weekday(local.toLocalDate()):days==-1?"昨天":days==1?"明天":TimeEngine.dayDelta(nowDay,local.toLocalDate());
            String meta=DAY.format(local)+" · "+suffix;
            if(!meta.contentEquals(clockMeta[i].getText()))clockMeta[i].setText(meta);
        }
        if(focusNumber!=null){
            FocusEngine.Snapshot state=focus.snapshot();
            if(lastFocusStage>=0 && (lastFocusStage!=state.stageIndex||lastFocusStatus!=state.status))focus.refresh();
            lastFocusStage=state.stageIndex;lastFocusStatus=state.status;
            updateLabel(focusNumber,FocusEngine.formatDuration(state.remainingMillis));
            updateLabel(focusSummary,state.status==FocusEngine.COMPLETED?"全部完成":state.label+" · 第 "+(state.stageIndex+1)+" / "+state.stageCount+" 段");
            updateLabel(focusNext,state.name+(state.nextLabel==null||state.nextLabel.trim().isEmpty()?"":" · 下一段 "+state.nextLabel));
            focusProgress.setProgress((int)Math.max(0,Math.min(1000,state.progress*1000)));
            updateLabel(focusToggle,state.running?"暂停":state.status==FocusEngine.PAUSED?"继续":state.status==FocusEngine.COMPLETED?"再来一次":"开始");
        }
        if(focusWarning!=null){
            String message=focus.warning();
            if(!message.contentEquals(focusWarning.getText()))focusWarning.setText(message);
            focusWarning.setVisibility(message.isEmpty()?View.GONE:View.VISIBLE);
        }
        ZonedDateTime bj=instant.atZone(TimeEngine.BEIJING);int minute=bj.getHour()*60+bj.getMinute();if(timeline!=null&&minute!=lastTimelineMinute){lastTimelineMinute=minute;timeline.invalidate();}
    }
    private void editTask(PlannerData.Task existing){
        LinearLayout form=form();EditText title=input(form,"事项名称",existing==null?"":existing.title,false),notes=input(form,"备注",existing==null?"":existing.notes,false);LocalDate[] date={existing==null?selected:existing.date};Button dateButton=button("日期 · "+date[0],false);dateButton.setOnClickListener(v->pickDate(date[0],chosen->{date[0]=chosen;dateButton.setText("日期 · "+chosen);}));form.addView(dateButton);CheckBox priority=check(form,"重要事项",existing!=null&&existing.important),completed=check(form,"已完成",existing!=null&&existing.completed);
        AlertDialog dialog=editor(existing==null?"添加事项":"编辑事项",form);dialog.setButton(AlertDialog.BUTTON_POSITIVE,"保存",(d,w)->{});if(existing!=null)dialog.setButton(AlertDialog.BUTTON_NEUTRAL,"删除",(d,w)->confirmDelete("删除这条事项？",()->store.deleteTask(existing.id)));dialog.show();dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{try{PlannerData.Task task=new PlannerData.Task();task.id=existing==null?UUID.randomUUID().toString():existing.id;task.title=title.getText().toString().trim();task.notes=notes.getText().toString();task.date=date[0];task.important=priority.isChecked();task.completed=completed.isChecked();store.saveTask(task);dialog.dismiss();changed();}catch(RuntimeException error){error(error);}});
    }
    private void editCourse(PlannerData.Course existing){
        LinearLayout form=form();EditText title=input(form,"课程／活动名称",existing==null?"":existing.title,false),location=input(form,"地点",existing==null?"":existing.location,false);form.addView(text("每周星期",12,MUTED,false));Spinner weekday=spinner(new String[]{"周一","周二","周三","周四","周五","周六","周日"},existing==null?selected.getDayOfWeek().getValue()-1:existing.weekday-1);form.addView(weekday);LinearLayout time=row();EditText start=input(time,"开始 HH:mm",existing==null?"09:00":DayTimelineView.time(existing.startMinute),false),end=input(time,"结束 HH:mm（允许24:00）",existing==null?"10:30":DayTimelineView.time(existing.endMinute),false);form.addView(time);
        LocalDate[] semester={existing==null?selected.minusDays(selected.getDayOfWeek().getValue()-1):existing.semesterStart};Button semesterButton=button("第一周周一 · "+semester[0],false);semesterButton.setOnClickListener(v->pickDate(semester[0],chosen->{semester[0]=chosen;semesterButton.setText("第一周周一 · "+chosen);}));form.addView(semesterButton);
        EditText first=input(form,"开始周",existing==null?"1":Integer.toString(existing.firstWeek),true),last=input(form,"结束周",existing==null?"18":Integer.toString(existing.lastWeek),true);form.addView(text("重复规则",12,MUTED,false));Spinner pattern=spinner(new String[]{"每周","单周","双周"},existing==null?0:existing.weekPattern);form.addView(pattern);
        AlertDialog dialog=editor(existing==null?"添加课程／活动":"编辑课程／活动",form);dialog.setButton(AlertDialog.BUTTON_POSITIVE,"保存",(d,w)->{});if(existing!=null)dialog.setButton(AlertDialog.BUTTON_NEUTRAL,"删除",(d,w)->confirmDelete("删除这条课程规则？",()->store.deleteCourse(existing.id)));dialog.show();dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{try{PlannerData.Course course=new PlannerData.Course();course.id=existing==null?UUID.randomUUID().toString():existing.id;course.title=title.getText().toString().trim();course.location=location.getText().toString().trim();course.folder=existing==null?"":existing.folder;course.weekday=weekday.getSelectedItemPosition()+1;course.startMinute=parseTime(start.getText().toString(),false);course.endMinute=parseTime(end.getText().toString(),true);course.semesterStart=semester[0];course.firstWeek=integer(first);course.lastWeek=integer(last);course.weekPattern=pattern.getSelectedItemPosition();PlannerData.validateSemesterEdit(existing,course.semesterStart);store.saveCourse(course);dialog.dismiss();changed();}catch(RuntimeException error){error(error);}});
    }
    private void editPlan(){
        FocusEngine.Snapshot current=focus.snapshot();int[] values=planValues(current.sequence);LinearLayout form=form();EditText name=input(form,"计划名称",current.name,false),total=input(form,"总时长（分钟，包含休息）",Integer.toString(values[0]),true),work=input(form,"每段专注（分钟）",Integer.toString(values[1]),true),rest=input(form,"每次休息（分钟）",Integer.toString(values[2]),true);addPlanPreview(form,name,total,work,rest);form.addView(text("保存后按总时长生成计划，不会改动课程或事项。",12,MUTED,false));AlertDialog dialog=editor("专注计划",form);dialog.setButton(AlertDialog.BUTTON_POSITIVE,"生成并保存",(d,w)->{});dialog.show();dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{try{final int t=integer(total),w=integer(work),r=integer(rest);Runnable save=()->{try{focus.setPlan(name.getText().toString().trim(),t,w,r);dialog.dismiss();render();}catch(RuntimeException error){error(error);}};if(focus.needsRecovery())new AlertDialog.Builder(this)
                .setTitle("替换损坏的专注存档？").setMessage("将使用新计划并重置专注进度，课程和事项保持不变。")
                .setNegativeButton("取消",null).setPositiveButton("替换并保存",(d,which)->save.run()).show();
            else if(current.status==1||current.status==2)new AlertDialog.Builder(this).setTitle("重置当前计时进度？").setMessage("将保留新计划，并从第一段重新开始。").setNegativeButton("取消",null).setPositiveButton("保存并重置",(d,which)->save.run()).show();else save.run();}catch(RuntimeException error){error(error);}});
    }
    private void confirmDelete(String title,Runnable action){new AlertDialog.Builder(this).setTitle(title).setNegativeButton("取消",null).setPositiveButton("删除",(d,w)->{try{action.run();changed();}catch(RuntimeException error){error(error);}}).show();}
    private void changed(){
        render();
        try{WorkspaceWidgetRenderer.updateAll(this);CompactMetadataRefreshReceiver.schedule(this);}
        catch(RuntimeException e){Toast.makeText(this,"日程已保存，桌面将在下次刷新时更新。",Toast.LENGTH_LONG).show();}
    }
    private void pickDate(LocalDate initial,java.util.function.Consumer<LocalDate> result){DatePickerDialog picker=new DatePickerDialog(this,(view,y,m,d)->result.accept(LocalDate.of(y,m+1,d)),initial.getYear(),initial.getMonthValue()-1,initial.getDayOfMonth());
        picker.getDatePicker().setMinDate(LocalDate.of(1900,1,1).atStartOfDay(java.time.ZoneId.systemDefault()).toInstant().toEpochMilli());
        picker.getDatePicker().setMaxDate(LocalDate.of(2100,12,31).atTime(23,59).atZone(java.time.ZoneId.systemDefault()).toInstant().toEpochMilli());picker.show();}
    private void requestReminderPermission(){
        if(Build.VERSION.SDK_INT>=33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED){
            requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS},712);
        }else if(focus.notificationsEnabled())requestExactPermission();
    }
    @Override public void onRequestPermissionsResult(int request,String[] permissions,int[] grants){
        super.onRequestPermissionsResult(request,permissions,grants);
        if(request!=712||!focus.enhancedReminderEnabled()||isFinishing()||isDestroyed())return;
        render();
        if(grants.length>0&&grants[0]==PackageManager.PERMISSION_GRANTED&&focus.notificationsEnabled())requestExactPermission();
    }
    private void requestExactPermission(){
        if(Build.VERSION.SDK_INT<31||focus.canScheduleExact())return;
        new AlertDialog.Builder(this).setTitle("允许精确闹钟？")
            .setMessage("用于专注和休息结束时提醒。授权后自动更新正在运行的计时。暂不开启也能计时，普通提醒可能延迟。")
            .setNegativeButton("暂不设置",null)
            .setPositiveButton("去设置",(d,w)->{
                try{startActivity(new Intent(Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM,Uri.parse("package:"+getPackageName())));}
                catch(android.content.ActivityNotFoundException|SecurityException failure){
                    Toast.makeText(this,"请在系统设置中查找「闹钟和提醒」。",Toast.LENGTH_LONG).show();
                }
            }).show();
    }
    @Override protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(result!=RESULT_OK||data==null||data.getData()==null)return;
        Uri uri=data.getData();
        try{
            if(request==IMPORT){
                PlannerData.Bundle incoming=WorkspaceTransfer.parse(readDocument(uri));
                for(PlannerData.Course course:incoming.courses)course.folder="";
                WorkspaceStore.MergeSummary plan=store.summary(incoming);
                StringBuilder preview=new StringBuilder("新增 "+plan.added+" 条 · 重复 "+plan.duplicates+" 条 · 冲突 "+plan.conflicts+" 条\n");
                preview.append("同一 ID 内容不同时保留本机记录。");
                if(plan.added>0)preview.append("\n\n将新增以下内容").append(plan.added>6?"（前 6 条）":"");
                for(String title:plan.titles)preview.append("\n• ").append(title);
                AlertDialog.Builder dialog=new AlertDialog.Builder(this).setTitle("核对日程").setMessage(preview)
                    .setNegativeButton(plan.added==0?"关闭":"取消",null);
                if(plan.added>0)dialog.setPositiveButton("确认合并",(d,w)->{
                    try{
                        int count=store.merge(incoming);
                        Toast.makeText(this,"已新增 "+count+" 条，本机原有记录已保留。",Toast.LENGTH_LONG).show();
                        changed();
                    }catch(RuntimeException failure){error(failure);}
                });
                dialog.show();
            }else if(request==EXPORT){
                String xml=WorkspaceTransfer.portableXml(store.exportData());
                try(OutputStream out=getContentResolver().openOutputStream(uri,"wt")){
                    if(out==null)throw new java.io.IOException("无法写入所选文件");
                    out.write(xml.getBytes(StandardCharsets.UTF_8));
                }
                Toast.makeText(this,"日程已导出",Toast.LENGTH_SHORT).show();
            }
        }catch(Exception failure){error(failure);}
    }
    private String readDocument(Uri uri)throws java.io.IOException{try(InputStream in=getContentResolver().openInputStream(uri);ByteArrayOutputStream out=new ByteArrayOutputStream()){if(in==null)throw new java.io.IOException("无法读取所选文件");byte[] buffer=new byte[8192];int count;while((count=in.read(buffer))!=-1){if(out.size()+count>2*1024*1024)throw new java.io.IOException("日程文件不能超过2MB");out.write(buffer,0,count);}return StandardCharsets.UTF_8.newDecoder().decode(java.nio.ByteBuffer.wrap(out.toByteArray())).toString();}}
    private void error(Exception error){String message=error.getMessage();new AlertDialog.Builder(this).setTitle("请检查输入").setMessage(message==null?"无法完成操作，请检查内容后重试。":message).setPositiveButton("知道了",null).show();}
    private static int integer(EditText edit){try{return Integer.parseInt(edit.getText().toString().trim());}catch(NumberFormatException error){throw new IllegalArgumentException("分钟和周次需要填写整数。");}}
    private static int[] planValues(String sequence){int total=0,work=0,rest=0;for(String piece:sequence.split(",")){int minutes=Integer.parseInt(piece.substring(1));total+=minutes;if(piece.charAt(0)=='W'&&work==0)work=minutes;if(piece.charAt(0)=='B'&&rest==0)rest=minutes;}return new int[]{total,work==0?25:work,rest};}
    private void addPlanPreview(LinearLayout form,EditText name,EditText total,EditText work,EditText rest){TextView preview=text("",13,TEAL,false);form.addView(preview);Runnable refresh=()->{try{FocusEngine candidate=new FocusEngine();candidate.configure(name.getText().toString().trim(),integer(total),integer(work),integer(rest));String[] pieces=candidate.snapshot(0).sequence.split(",");StringBuilder value=new StringBuilder("计划预览 · "+pieces.length+" 段\n");for(int i=0;i<Math.min(pieces.length,16);i++){if(i>0)value.append(" → ");value.append(pieces[i].charAt(0)=='B'?"休息":"专注").append(pieces[i].substring(1)).append('分');}if(pieces.length>16)value.append(" …");preview.setText(value);}catch(RuntimeException error){preview.setText("填好计划名称与分钟数后显示分段预览。");}};android.text.TextWatcher watcher=new android.text.TextWatcher(){public void beforeTextChanged(CharSequence s,int start,int count,int after){}public void onTextChanged(CharSequence s,int start,int before,int count){refresh.run();}public void afterTextChanged(android.text.Editable value){}};for(EditText field:new EditText[]{name,total,work,rest})field.addTextChangedListener(watcher);refresh.run();}
    private static int parseTime(String value,boolean allowEnd){String[] parts=value.trim().split(":",-1);try{if(parts.length!=2)throw new NumberFormatException();int h=Integer.parseInt(parts[0]),m=Integer.parseInt(parts[1]);if(h<0||h>23||m<0||m>59){if(allowEnd&&h==24&&m==0)return 1440;throw new NumberFormatException();}return h*60+m;}catch(NumberFormatException error){throw new IllegalArgumentException("时间请填写 HH:mm，例如 09:30；结束可填24:00。");}}
    private AlertDialog editor(String title,LinearLayout form){ScrollView scroll=new ScrollView(this);scroll.addView(form);return new AlertDialog.Builder(this).setTitle(title).setView(scroll).setNegativeButton("取消",null).create();}
    private LinearLayout form(){LinearLayout form=column();form.setPadding(dp(20),dp(8),dp(20),dp(10));return form;}
    private EditText input(LinearLayout parent,String label,String value,boolean numeric){LinearLayout group=column();group.setPadding(0,dp(7),dp(4),dp(4));group.addView(text(label,12,MUTED,false));EditText edit=new EditText(this);edit.setText(value==null?"":value);edit.setTextSize(15);edit.setTextColor(INK);edit.setSingleLine(!"备注".equals(label));edit.setInputType(numeric?android.text.InputType.TYPE_CLASS_NUMBER:android.text.InputType.TYPE_CLASS_TEXT|(label.contains("名称")?android.text.InputType.TYPE_TEXT_FLAG_CAP_SENTENCES:0));edit.setContentDescription(label);group.addView(edit,new LinearLayout.LayoutParams(-1,-2));parent.addView(group,parent.getOrientation()==LinearLayout.HORIZONTAL?new LinearLayout.LayoutParams(0,-2,1):new LinearLayout.LayoutParams(-1,-2));return edit;}
    private CheckBox check(LinearLayout parent,String label,boolean checked){CheckBox view=new CheckBox(this);view.setText(label);view.setChecked(checked);view.setTextColor(INK);parent.addView(view);return view;}
    private Spinner spinner(String[] values,int selected){Spinner view=new Spinner(this);ArrayAdapter<String> adapter=new ArrayAdapter<>(this,android.R.layout.simple_spinner_dropdown_item,values);view.setAdapter(adapter);view.setSelection(selected);view.setMinimumHeight(dp(44));return view;}
    private LinearLayout column(){LinearLayout view=new LinearLayout(this);view.setOrientation(LinearLayout.VERTICAL);return view;}
    private LinearLayout row(){LinearLayout view=new LinearLayout(this);view.setOrientation(LinearLayout.HORIZONTAL);view.setGravity(Gravity.CENTER_VERTICAL);return view;}
    private LinearLayout card(){LinearLayout view=column();view.setPadding(dp(16),dp(16),dp(16),dp(16));GradientDrawable shape=new GradientDrawable();shape.setColor(PAPER);shape.setCornerRadius(dp(18));shape.setStroke(dp(1),0xffe1e8df);view.setBackground(shape);return view;}
    private TextView text(String value,int size,int color,boolean bold){TextView view=new TextView(this);view.setText(value);view.setTextSize(size);view.setTextColor(color);view.setIncludeFontPadding(false);view.setLineSpacing(dp(3),1);if(bold)view.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));return view;}
    private Button button(String value,boolean primary){Button view=new Button(this);view.setText(value);view.setTextSize(13);view.setAllCaps(false);view.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));view.setTextColor(primary?PAPER:TEAL);view.setMinimumHeight(dp(44));view.setMinHeight(dp(44));view.setMinWidth(0);view.setMinimumWidth(0);view.setPadding(dp(8),dp(7),dp(8),dp(7));GradientDrawable shape=new GradientDrawable();shape.setColor(primary?TEAL:LIGHT);shape.setCornerRadius(dp(12));view.setBackground(shape);view.setBackgroundTintList(null);view.setStateListAnimator(null);return view;}
    private void gap(LinearLayout parent,int value){View space=new View(this);space.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);parent.addView(space,new LinearLayout.LayoutParams(1,dp(value)));}
    private int dp(int value){return Math.round(value*getResources().getDisplayMetrics().density);}
}
