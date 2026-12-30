package com.tritime.app;

import android.app.Activity;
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
import android.widget.LinearLayout;
import android.widget.RadioButton;
import android.widget.RadioGroup;
import android.widget.ScrollView;
import android.widget.TextView;

/** Per-instance content configuration. No global mode is changed when cancelling. */
public final class WorkspaceWidgetConfigActivity extends Activity {
    private int widgetId=AppWidgetManager.INVALID_APPWIDGET_ID;
    private static final int BG=0xfff7f7f2,INK=0xff183934,MUTED=0xff61726c,TEAL=0xff176d67;
    @Override public void onCreate(Bundle state){
        super.onCreate(state);setResult(RESULT_CANCELED);
        widgetId=getIntent().getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID,AppWidgetManager.INVALID_APPWIDGET_ID);
        int kind=WorkspaceWidgetRenderer.kindForWidget(this,widgetId);
        if(kind<0||WorkspaceWidgetRenderer.isFocusOnly(kind)){finish();return;}
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        LinearLayout outer=new LinearLayout(this);outer.setOrientation(LinearLayout.VERTICAL);outer.setBackgroundColor(BG);
        outer.setOnApplyWindowInsetsListener((view,insets)->{
            if(Build.VERSION.SDK_INT>=30){android.graphics.Insets bars=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());view.setPadding(bars.left,bars.top,bars.right,bars.bottom);}
            else view.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());return insets;
        });setContentView(outer);
        ScrollView scroll=new ScrollView(this);LinearLayout content=new LinearLayout(this);content.setOrientation(LinearLayout.VERTICAL);content.setPadding(dp(24),dp(28),dp(24),dp(28));scroll.addView(content);outer.addView(scroll,new LinearLayout.LayoutParams(-1,-1));
        content.addView(text("选择这一个组件的内容",25,INK,true));gap(content,10);
        content.addView(text((kind==WorkspaceWidgetRenderer.LARGE?"4 × 4":"4 × 2")+" · 三地时间始终保留",14,MUTED,false));gap(content,24);
        RadioGroup choices=new RadioGroup(this);choices.setOrientation(RadioGroup.VERTICAL);
        RadioButton agenda=radio("时间 ＋ 日程",View.generateViewId());RadioButton focus=radio("时间 ＋ 番茄钟",View.generateViewId());
        choices.addView(agenda,new RadioGroup.LayoutParams(-1,dp(58)));choices.addView(focus,new RadioGroup.LayoutParams(-1,dp(58)));
        int selected=state==null?WorkspaceWidgetRenderer.mode(this,widgetId,kind):state.getInt("mode",WorkspaceWidgetRenderer.AGENDA_MODE);
        choices.check(selected==WorkspaceWidgetRenderer.FOCUS_MODE?focus.getId():agenda.getId());content.addView(choices);gap(content,16);
        content.addView(text("每个桌面组件可以选择不同内容。\n日程按北京时间显示；所有番茄钟与应用共用同一个专注计划。",14,MUTED,false));gap(content,28);
        Button save=new Button(this);save.setText("保存组件");save.setAllCaps(false);save.setTextSize(15);save.setTextColor(0xffffffff);save.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));
        GradientDrawable background=new GradientDrawable();background.setColor(TEAL);background.setCornerRadius(dp(13));save.setBackground(background);save.setBackgroundTintList(null);content.addView(save,new LinearLayout.LayoutParams(-1,dp(52)));
        save.setOnClickListener(view->{
            if(WorkspaceWidgetRenderer.kindForWidget(this,widgetId)<0){finish();return;}
            WorkspaceWidgetRenderer.setMode(this,widgetId,choices.getCheckedRadioButtonId()==focus.getId()?WorkspaceWidgetRenderer.FOCUS_MODE:WorkspaceWidgetRenderer.AGENDA_MODE);
            WorkspaceWidgetRenderer.updateWidget(this,widgetId);
            CompactMetadataRefreshReceiver.schedule(this);
            setResult(RESULT_OK,new Intent().putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID,widgetId));finish();
        });
        choices.setOnCheckedChangeListener((group,checkedId)->getIntent().putExtra("selected_mode",checkedId==focus.getId()?WorkspaceWidgetRenderer.FOCUS_MODE:WorkspaceWidgetRenderer.AGENDA_MODE));
        getIntent().putExtra("selected_mode",selected);outer.requestApplyInsets();
    }
    @Override protected void onSaveInstanceState(Bundle out){super.onSaveInstanceState(out);out.putInt("mode",getIntent().getIntExtra("selected_mode",WorkspaceWidgetRenderer.AGENDA_MODE));}
    private RadioButton radio(String value,int id){RadioButton item=new RadioButton(this);item.setId(id);item.setText(value);item.setTextColor(INK);item.setTextSize(16);item.setButtonTintList(android.content.res.ColorStateList.valueOf(TEAL));item.setPadding(dp(8),0,dp(8),0);return item;}
    private TextView text(String value,int size,int color,boolean bold){TextView item=new TextView(this);item.setText(value);item.setTextSize(size);item.setTextColor(color);item.setIncludeFontPadding(false);item.setLineSpacing(dp(5),1);if(bold)item.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));return item;}
    private void gap(LinearLayout parent,int height){View gap=new View(this);gap.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);parent.addView(gap,new LinearLayout.LayoutParams(1,dp(height)));}
    private int dp(int value){return Math.round(value*getResources().getDisplayMetrics().density);}
}
