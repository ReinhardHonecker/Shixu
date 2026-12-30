package com.tritime.app;

import android.app.Activity;
import android.content.Context;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.os.Build;
import android.os.Bundle;
import android.text.Editable;
import android.text.TextUtils;
import android.text.TextWatcher;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;
import android.widget.BaseAdapter;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ListView;
import android.widget.TextView;
import android.widget.Toast;
import java.time.Instant;
import java.time.ZonedDateTime;
import java.util.List;

/** Changes stay here until Save. Reusing a city swaps two slots, including after rotation. */
public final class ClockCityActivity extends Activity {
    private static final int BACK=0xfff5f7f4,INK=0xff183934,MUTED=0xff536b64,TEAL=0xff126761,
        PAPER=0xffffffff,TINT=0xffe1f1ea,LINE=0xffdbe6df;
    private static final int[] COLOR={0xff8e5d22,0xff11695f,0xff53669d};
    private final TextView[] slotCities=new TextView[3],slotTimes=new TextView[3],slotRoles=new TextView[3];
    private final LinearLayout[] slots=new LinearLayout[3];
    private ClockCity[] draft;
    private int active;
    private ClockDirectory directory;
    private EditText query;
    private ListView results;
    private LinearLayout cards,footer,search;
    private TextView hint;
    private final CityAdapter adapter=new CityAdapter();
    private List<ClockCity> shown;
    private Instant preview;
    private final Runnable minuteTick=new Runnable(){
        @Override public void run(){
            preview=Instant.now(); refresh();
            query.postDelayed(this,60000-System.currentTimeMillis()%60000);
        }
    };
    private int dp(int n){return Math.round(n*getResources().getDisplayMetrics().density);}

    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        setResult(RESULT_CANCELED);
        try{directory=CityPreferences.directory(this);}
        catch(IllegalStateException e){Toast.makeText(this,e.getMessage(),Toast.LENGTH_LONG).show();finish();return;}
        draft=TimeEngine.selection();
        active=Math.max(0,Math.min(2,getIntent().getIntExtra("slot",0)));
        if(state!=null){
            try{draft=directory.decode(state.getString("draft",""));}
            catch(IllegalArgumentException ignored){draft=TimeEngine.selection();}
            active=Math.max(0,Math.min(2,state.getInt("active",active)));
        }
        preview=Instant.now();
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        LinearLayout root=new LinearLayout(this){
            @Override protected void onMeasure(int widthMeasureSpec,int heightMeasureSpec){
                // Keep the results tappable on small phones and with a visible IME.
                if(footer!=null)fitEditor(MeasureSpec.getSize(heightMeasureSpec)-getPaddingTop()-getPaddingBottom());
                super.onMeasure(widthMeasureSpec,heightMeasureSpec);
            }
        };
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(BACK);
        root.setOnApplyWindowInsetsListener((view, insets)->{
            if(Build.VERSION.SDK_INT>=30){
                android.graphics.Insets bars=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout()|WindowInsets.Type.ime());
                view.setPadding(bars.left,bars.top,bars.right,bars.bottom);
            }else view.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());
            return insets;
        });
        setContentView(root);
        LinearLayout top=row();
        top.setPadding(dp(12),dp(6),dp(14),dp(6));
        Button cancel=button("取消",false);
        cancel.setOnClickListener(v->finish());
        top.addView(cancel,new LinearLayout.LayoutParams(dp(58),dp(44)));
        TextView title=text("编辑三地时钟",19,INK,true);
        title.setAutoSizeTextTypeUniformWithConfiguration(12,19,1,TypedValue.COMPLEX_UNIT_SP);
        title.setGravity(Gravity.CENTER);
        top.addView(title,weight(44));
        Button save=button("保存",true);
        save.setOnClickListener(v->save());
        top.addView(save,new LinearLayout.LayoutParams(dp(64),dp(44)));
        root.addView(top);
        LinearLayout controls=column();
        controls.setPadding(dp(16),dp(5),dp(16),dp(4));
        cards=row();
        for(int i=0;i<3;i++){
            final int index=i;
            LinearLayout card=slots[i]=column();
            card.setPadding(dp(6),dp(7),dp(6),dp(7));
            card.setGravity(Gravity.CENTER);
            TextView role=slotRoles[i]=text(i==0?"主时钟":"时钟 "+(i+1),11,MUTED,false);
            role.setGravity(Gravity.CENTER);
            card.addView(role,new LinearLayout.LayoutParams(-1,dp(17)));
            slotCities[i]=text("",15,COLOR[i],true);
            slotCities[i].setGravity(Gravity.CENTER);
            slotCities[i].setAutoSizeTextTypeUniformWithConfiguration(10,15,1,TypedValue.COMPLEX_UNIT_SP);
            card.addView(slotCities[i],new LinearLayout.LayoutParams(-1,dp(24)));
            slotTimes[i]=text("",17,INK,true);
            slotTimes[i].setGravity(Gravity.CENTER);
            slotTimes[i].setFontFeatureSettings("tnum");
            card.addView(slotTimes[i],new LinearLayout.LayoutParams(-1,dp(23)));
            card.setFocusable(true);
            card.setOnClickListener(v->{active=index;query.setText("");refresh();query.requestFocus();});
            LinearLayout.LayoutParams p=weight(82);
            if(i!=0)p.setMarginStart(dp(7));
            cards.addView(card,p);
        }
        controls.addView(cards);
        search=row();
        search.setPadding(0,dp(12),0,dp(3));
        query=new EditText(this);
        query.setSingleLine(true);
        query.setTextColor(INK);
        query.setTextSize(14);
        query.setHint("城市、拼音、英文或 UTC+8");
        query.setContentDescription("搜索城市或时区");
        query.setHintTextColor(MUTED);
        query.setBackground(shape(PAPER,LINE,13));
        query.setPadding(dp(12),0,dp(10),0);
        query.setImeOptions(EditorInfo.IME_ACTION_SEARCH);
        query.setInputType(android.text.InputType.TYPE_CLASS_TEXT|android.text.InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        search.addView(query,weight(48));
        Button clear=button("清空",false);
        clear.setOnClickListener(v->query.setText(""));
        search.addView(clear,new LinearLayout.LayoutParams(dp(54),dp(48)));
        controls.addView(search);
        hint=text("",12,MUTED,false);
        hint.setSingleLine(false);hint.setMaxLines(2);
        hint.setPadding(dp(2),dp(6),0,dp(6));
        controls.addView(hint);
        root.addView(controls);
        shown=directory.available;
        results=new ListView(this);
        results.setBackgroundColor(PAPER);
        results.setDivider(new android.graphics.drawable.ColorDrawable(LINE));
        results.setDividerHeight(1);
        results.setAdapter(adapter);
        results.setOnItemClickListener((parent,view,position,id)->choose(shown.get(position)));
        root.addView(results,new LinearLayout.LayoutParams(-1,0,1));
        footer=row();
        footer.setPadding(dp(14),dp(4),dp(14),dp(4));
        Button reset=button("恢复默认",false);
        reset.setOnClickListener(v->{draft=TimeEngine.defaults();active=0;query.setText("");refresh();});
        Button local=button("使用本机时区",false);
        local.setOnClickListener(v->{ClockCity item=directory.local(draft);if(item!=null)choose(item);else hint.setText("没有匹配的本机时区，请按城市搜索。");});
        footer.addView(reset,weight(44));footer.addView(local,weight(44));
        root.addView(footer);
        query.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void afterTextChanged(Editable s){}
            public void onTextChanged(CharSequence s,int start,int before,int count){
                refresh();results.setSelection(0);
            }
        });
        query.setOnEditorActionListener((v,action,event)->{
            if(action!=EditorInfo.IME_ACTION_SEARCH)return false;
            if(!shown.isEmpty())choose(shown.get(0));
            return true;
        });
        if(state!=null)query.setText(state.getString("query",""));
        refresh();
        root.requestApplyInsets();
    }
    private void fitEditor(int height){
        boolean tight=height<dp(405),veryTight=height<dp(295);
        boolean hideActions=height<dp(350);
        hint.setVisibility(tight?View.GONE:View.VISIBLE);
        footer.setVisibility(hideActions?View.GONE:View.VISIBLE);
        cards.setVisibility(height<dp(217)?View.GONE:View.VISIBLE);
        int inset=dp(tight?4:7);
        for(int i=0;i<3;i++){
            slotRoles[i].setVisibility(tight?View.GONE:View.VISIBLE);
            slotTimes[i].setVisibility(veryTight?View.GONE:View.VISIBLE);
            slots[i].setPadding(dp(6),inset,dp(6),inset);
            slots[i].getLayoutParams().height=dp(veryTight?40:tight?58:82);
        }
        search.setPadding(0,dp(tight?5:12),0,dp(3));
    }
    @Override protected void onSaveInstanceState(Bundle out){
        super.onSaveInstanceState(out);
        if(query!=null){out.putString("draft",ClockDirectory.encode(draft));out.putInt("active",active);out.putString("query",query.getText().toString());}
    }
    @Override protected void onResume(){
        super.onResume();
        if(query!=null){query.removeCallbacks(minuteTick);minuteTick.run();}
    }
    @Override protected void onPause(){if(query!=null)query.removeCallbacks(minuteTick);super.onPause();}
    private void choose(ClockCity city){
        draft=ClockDirectory.replace(draft,active,city);
        InputMethodManager keyboard=(InputMethodManager)getSystemService(Context.INPUT_METHOD_SERVICE);
        if(keyboard!=null)keyboard.hideSoftInputFromWindow(query.getWindowToken(),0);
        refresh();
        hint.setText("已选择 "+city.name+"，保存后同步到换算和桌面组件。");
    }
    private void refresh(){
        for(int i=0;i<3;i++){
            ClockCity city=draft[i];
            slots[i].setSelected(i==active);
            slots[i].setBackground(shape(i==active?TINT:PAPER,i==active?TEAL:LINE,14));
            slots[i].setContentDescription("时钟 "+(i+1)+"，"+city.label()+(i==active?"，正在编辑":""));
            slotCities[i].setText(city.name);
            slotTimes[i].setText(TimeEngine.TIME.format(city.at(preview)));
        }
        shown=directory.search(query.getText().toString(),preview);
        hint.setText(shown.isEmpty()?"没有匹配的城市，请试试地区或 UTC 偏移。":
            "更换"+(active==0?"主时钟":"时钟 "+(active+1))+"  ·  选已显示的城市可交换位置。日程按北京时间。");
        adapter.notifyDataSetChanged();
    }
    private void save(){
        try{CityPreferences.save(this,draft);}
        catch(IllegalArgumentException|IllegalStateException e){Toast.makeText(this,e.getMessage(),Toast.LENGTH_LONG).show();return;}
        if(!CityPreferences.refreshWidgets(this))Toast.makeText(this,"城市已保存，部分组件将在桌面刷新时更新。",Toast.LENGTH_LONG).show();
        setResult(RESULT_OK);finish();
    }
    private final class CityAdapter extends BaseAdapter {
        public int getCount(){return shown.size();}
        public ClockCity getItem(int index){return shown.get(index);}
        public long getItemId(int index){return index;}
        @Override public View getView(int position,View reusable,ViewGroup parent){
            CityLine line=(CityLine)reusable;
            if(line==null)line=new CityLine();
            ClockCity city=getItem(position);
            int picked=-1;
            for(int i=0;i<3;i++)if(draft[i].key.equals(city.key))picked=i;
            ZonedDateTime local=city.at(preview);
            line.setBackgroundColor(picked==active?TINT:PAPER);
            line.title.setText(city.label().length()>10?city.name:city.label());
            line.title.setTextColor(picked<0?INK:COLOR[picked]);
            line.detail.setText(city.label().length()>10?city.region+" · "+city.zone.getId():city.zone.getId());
            line.when.setText(TimeEngine.TIME.format(local));
            line.offset.setText(TimeEngine.utcOffset(local.getOffset()));
            line.badge.setText(picked<0?"":picked==active?"当前":"交换 "+(picked+1));
            line.setContentDescription(city.label()+"，"+line.when.getText()+"，"+line.offset.getText()+" "+line.badge.getText());
            return line;
        }
    }
    private final class CityLine extends LinearLayout {
        final TextView title,detail,when,offset,badge;
        CityLine(){
            super(ClockCityActivity.this);
            setOrientation(HORIZONTAL);setGravity(Gravity.CENTER_VERTICAL);
            setPadding(dp(19),dp(10),dp(18),dp(10));
            LinearLayout place=column(),time=column();
            title=text("",15,INK,true);detail=text("",11,MUTED,false);
            title.setSingleLine(false);title.setMaxLines(2);
            place.addView(title);place.addView(detail);addView(place,weight(-2));
            badge=text("",11,TEAL,true);badge.setGravity(Gravity.END);
            addView(badge,new LinearLayout.LayoutParams(dp(47),-2));
            when=text("",18,INK,true);when.setGravity(Gravity.END);when.setFontFeatureSettings("tnum");
            offset=text("",11,MUTED,false);offset.setGravity(Gravity.END);
            time.addView(when);time.addView(offset);addView(time,new LinearLayout.LayoutParams(dp(84),-2));
        }
    }
    private LinearLayout column(){LinearLayout l=new LinearLayout(this);l.setOrientation(LinearLayout.VERTICAL);return l;}
    private LinearLayout row(){LinearLayout l=new LinearLayout(this);l.setGravity(Gravity.CENTER_VERTICAL);return l;}
    private LinearLayout.LayoutParams weight(int height){return new LinearLayout.LayoutParams(0,height<0?height:dp(height),1);}
    private GradientDrawable shape(int fill,int edge,int radius){
        GradientDrawable background=new GradientDrawable();background.setColor(fill);background.setCornerRadius(dp(radius));background.setStroke(dp(1),edge);return background;
    }
    private TextView text(String s,int size,int color,boolean bold){
        TextView t=new TextView(this);t.setText(s);t.setTextSize(size);t.setTextColor(color);t.setIncludeFontPadding(false);
        t.setMaxLines(1);t.setHorizontallyScrolling(false);t.setEllipsize(TextUtils.TruncateAt.END);
        if(bold)t.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));return t;
    }
    private Button button(String label,boolean primary){
        Button b=new Button(this);b.setText(label);b.setTextSize(14);b.setTextColor(primary?PAPER:TEAL);
        b.setAllCaps(false);b.setMinWidth(0);b.setMinimumWidth(0);b.setMinHeight(0);b.setMinimumHeight(0);
        b.setPadding(dp(4),0,dp(4),0);b.setBackground(shape(primary?TEAL:BACK,primary?TEAL:BACK,12));
        b.setBackgroundTintList(null);b.setStateListAnimator(null);return b;
    }
}
