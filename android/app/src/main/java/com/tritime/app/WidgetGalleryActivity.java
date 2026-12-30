package com.tritime.app;

import android.app.Activity;
import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.content.Intent;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.os.Build;
import android.os.Bundle;
import android.view.Gravity;
import android.view.View;
import android.view.WindowInsets;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;

/** Live previews use the identical RemoteViews as the real home-screen widgets. */
public final class WidgetGalleryActivity extends Activity {
    private static final int BG=0xfff7f7f2,INK=0xff183934,MUTED=0xff61726c,TEAL=0xff176d67;
    private final String[] titles={"三行 · 实时详情","纵向 · 秒秒同步","深色 · 大数字","紧凑横条 · 一行三地"};
    private final String[] details={"4 × 2  ·  地点在左，时间与时区在右","2 × 4  ·  逐行显示，精确到秒","4 × 3  ·  深青底色，突出数字","4 × 1  ·  保留大数字，压缩上下留白"};
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        LinearLayout root=column();root.setBackgroundColor(BG);
        root.setOnApplyWindowInsetsListener((view,insets)->{
            if(Build.VERSION.SDK_INT>=30){android.graphics.Insets bars=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());view.setPadding(bars.left,bars.top,bars.right,bars.bottom);}
            else view.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());
            return insets;
        });
        setContentView(root);
        LinearLayout header=new LinearLayout(this);header.setGravity(Gravity.CENTER_VERTICAL);header.setPadding(dp(18),dp(8),dp(20),dp(8));
        Button back=button("返回",false);back.setOnClickListener(v->finish());header.addView(back,new LinearLayout.LayoutParams(dp(64),dp(48)));
        TextView heading=text("桌面小组件",20,INK,true);heading.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);header.addView(heading,new LinearLayout.LayoutParams(0,dp(48),1));root.addView(header);
        ScrollView scroll=new ScrollView(this);scroll.setFillViewport(true);LinearLayout body=column();body.setPadding(dp(20),dp(12),dp(20),dp(28));scroll.addView(body);root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        body.addView(text("三个地方，同一时刻",27,INK,true));gap(body,8);body.addView(text(TimeEngine.city(0).name+" · "+TimeEngine.city(1).name+" · "+TimeEngine.city(2).name+"\n在工作台编辑城市，已添加的时钟会一起更新。",13,MUTED,false));gap(body,24);
        for(int style:new int[]{WidgetRenderer.STRIP,WidgetRenderer.COMPACT,WidgetRenderer.VERTICAL,WidgetRenderer.DARK})addStyle(body,style);
        gap(body,8);body.addView(text("时间与安排",25,INK,true));gap(body,8);
        body.addView(text("组合组件可选日程或专注。所有番茄钟共用一份计时进度。",13,MUTED,false));gap(body,22);
        addWorkspaceStyle(body,WorkspaceWidgetRenderer.COMPACT,"组合 · 4 × 2",190);
        addWorkspaceStyle(body,WorkspaceWidgetRenderer.LARGE,"组合 · 4 × 4",350);
        addWorkspaceStyle(body,WorkspaceWidgetRenderer.FOCUS,"独立番茄钟 · 2 × 2",190);
        addWorkspaceStyle(body,WorkspaceWidgetRenderer.FOCUS_STRIP,"独立番茄钟 · 4 × 1 横条",66);
        body.addView(text("点击原有时钟组件可打开换算，组合组件可打开对应的日程或专注。长按桌面上的小组件可调整大小；可用格数由手机桌面决定。\n\n如果添加按钮不可用：长按桌面空白处，进入“小组件／窗口小工具”，查找“时序（原TriTime）”。",12,MUTED,false));
        root.requestApplyInsets();
    }
    private void addStyle(LinearLayout parent,int style){
        parent.addView(text(titles[style],19,INK,true));gap(parent,5);parent.addView(text(details[style],12,MUTED,false));gap(parent,12);
        FrameLayout preview=new FrameLayout(this);preview.setContentDescription(titles[style]+"实时预览");
        View content=WidgetRenderer.create(this,style,previewWidth(style)).apply(this,preview);
        FrameLayout.LayoutParams size=new FrameLayout.LayoutParams(style==WidgetRenderer.VERTICAL?dp(176):-1,-1,Gravity.CENTER);
        preview.addView(content,size);parent.addView(preview,new LinearLayout.LayoutParams(-1,dp(style==WidgetRenderer.STRIP?66:style==WidgetRenderer.COMPACT?168:style==WidgetRenderer.VERTICAL?290:218)));gap(parent,12);
        Button add=button("添加到桌面",true);add.setContentDescription("添加"+titles[style]+"三地时钟到桌面");add.setOnClickListener(v->requestPin(style));parent.addView(add,new LinearLayout.LayoutParams(-1,dp(50)));gap(parent,30);
    }
    private int previewWidth(int style){
        return style==WidgetRenderer.VERTICAL?176:Math.max(220,getResources().getConfiguration().screenWidthDp-40);
    }
    private void requestPin(int style){
        AppWidgetManager manager=AppWidgetManager.getInstance(this);
        if(!manager.isRequestPinAppWidgetSupported()){
            Toast.makeText(this,"请长按桌面空白处，在小组件中找到时序（原TriTime）",Toast.LENGTH_LONG).show();return;
        }
        Bundle extras=new Bundle();extras.putParcelable(AppWidgetManager.EXTRA_APPWIDGET_PREVIEW,WidgetRenderer.create(this,style,previewWidth(style)));
        Intent callbackIntent=new Intent(this,WidgetPinReceiver.class).setAction("com.tritime.app.WIDGET_PINNED");
        int flags=PendingIntent.FLAG_UPDATE_CURRENT|(Build.VERSION.SDK_INT>=31?PendingIntent.FLAG_MUTABLE:0);
        PendingIntent callback=PendingIntent.getBroadcast(this,300+style,callbackIntent,flags);
        try{
            boolean accepted=manager.requestPinAppWidget(WidgetRenderer.provider(this,style),extras,callback);
            Toast.makeText(this,accepted?"请在系统窗口中确认添加":"请从桌面的小组件列表添加时序（原TriTime）",Toast.LENGTH_LONG).show();
        }catch(IllegalStateException error){Toast.makeText(this,"请返回此页面后重试添加",Toast.LENGTH_SHORT).show();}
    }
    private void addWorkspaceStyle(LinearLayout parent,int kind,String title,int height){
        parent.addView(text(title,19,INK,true));gap(parent,7);
        parent.addView(text(WorkspaceWidgetRenderer.isFocusOnly(kind)?kind==WorkspaceWidgetRenderer.FOCUS_STRIP?"一行看阶段与计时，右侧直接开始／暂停":"大数字、当前阶段与开始／暂停":"上方看三地时间，下方选择自己的日程或专注",12,MUTED,false));gap(parent,12);
        FrameLayout preview=new FrameLayout(this);preview.setContentDescription(title+"实时预览");
        View content=WorkspaceWidgetRenderer.preview(this,kind,WorkspaceWidgetRenderer.isFocusOnly(kind)?WorkspaceWidgetRenderer.FOCUS_MODE:WorkspaceWidgetRenderer.AGENDA_MODE).apply(this,preview);
        preview.addView(content,new FrameLayout.LayoutParams(kind==WorkspaceWidgetRenderer.FOCUS?dp(180):-1,-1,Gravity.CENTER));
        parent.addView(preview,new LinearLayout.LayoutParams(-1,dp(height)));gap(parent,12);
        if(WorkspaceWidgetRenderer.isFocusOnly(kind)){Button add=button(kind==WorkspaceWidgetRenderer.FOCUS_STRIP?"添加 4×1 番茄横条":"添加独立番茄钟",true);add.setOnClickListener(v->requestWorkspacePin(kind,WorkspaceWidgetRenderer.FOCUS_MODE));parent.addView(add,new LinearLayout.LayoutParams(-1,dp(50)));}
        else{
            LinearLayout choices=new LinearLayout(this);choices.setOrientation(LinearLayout.HORIZONTAL);
            Button agenda=button("添加时间＋日程",true),focus=button("添加时间＋番茄",false);
            LinearLayout.LayoutParams first=new LinearLayout.LayoutParams(0,dp(50),1);first.setMarginEnd(dp(8));
            choices.addView(agenda,first);choices.addView(focus,new LinearLayout.LayoutParams(0,dp(50),1));
            agenda.setOnClickListener(v->requestWorkspacePin(kind,WorkspaceWidgetRenderer.AGENDA_MODE));focus.setOnClickListener(v->requestWorkspacePin(kind,WorkspaceWidgetRenderer.FOCUS_MODE));parent.addView(choices);
        }
        gap(parent,30);
    }
    private void requestWorkspacePin(int kind,int mode){
        AppWidgetManager manager=AppWidgetManager.getInstance(this);
        if(!manager.isRequestPinAppWidgetSupported()){Toast.makeText(this,"请在桌面的小组件列表中选择“时间与安排”或“番茄专注”",Toast.LENGTH_LONG).show();return;}
        Bundle extras=new Bundle();extras.putParcelable(AppWidgetManager.EXTRA_APPWIDGET_PREVIEW,WorkspaceWidgetRenderer.preview(this,kind,mode));
        Intent callbackIntent=new Intent(this,WorkspaceWidgetActionReceiver.class).setAction(WorkspaceWidgetActionReceiver.ACTION_PINNED)
            .setData(android.net.Uri.parse("shixu://workspace/pinned/"+kind+"/"+mode)).putExtra("kind",kind).putExtra("mode",mode);
        int flags=PendingIntent.FLAG_UPDATE_CURRENT|(Build.VERSION.SDK_INT>=31?PendingIntent.FLAG_MUTABLE:0);
        PendingIntent callback=PendingIntent.getBroadcast(this,7200+kind*10+mode,callbackIntent,flags);
        try{boolean accepted=manager.requestPinAppWidget(WorkspaceWidgetRenderer.provider(this,kind),extras,callback);Toast.makeText(this,accepted?"请在系统窗口中确认添加":"请从桌面的小组件列表添加",Toast.LENGTH_LONG).show();}
        catch(IllegalStateException error){Toast.makeText(this,"请返回此页面后重试添加",Toast.LENGTH_SHORT).show();}
    }
    private LinearLayout column(){LinearLayout view=new LinearLayout(this);view.setOrientation(LinearLayout.VERTICAL);return view;}
    private TextView text(String value,int size,int color,boolean bold){TextView view=new TextView(this);view.setText(value);view.setTextSize(size);view.setTextColor(color);view.setIncludeFontPadding(false);view.setLineSpacing(dp(4),1);if(bold)view.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));return view;}
    private Button button(String value,boolean primary){Button button=new Button(this);button.setText(value);button.setTextSize(13);button.setAllCaps(false);button.setTextColor(primary?0xffffffff:TEAL);button.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));GradientDrawable shape=new GradientDrawable();shape.setColor(primary?TEAL:0xffe7f1eb);shape.setCornerRadius(dp(12));button.setBackground(shape);button.setBackgroundTintList(null);button.setMinimumHeight(dp(48));button.setMinHeight(dp(48));button.setPadding(dp(8),dp(8),dp(8),dp(8));button.setStateListAnimator(null);return button;}
    private void gap(LinearLayout parent,int size){View spacer=new View(this);spacer.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);parent.addView(spacer,new LinearLayout.LayoutParams(1,dp(size)));}
    private int dp(int value){return Math.round(value*getResources().getDisplayMetrics().density);}
}
