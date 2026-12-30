package com.tritime.app;

import android.app.Activity;
import android.app.Instrumentation;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProviderInfo;
import android.content.Context;
import android.graphics.Paint;
import android.graphics.Rect;
import android.graphics.Typeface;
import android.os.Build;
import android.os.Bundle;
import android.util.SizeF;
import android.util.TypedValue;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import android.widget.RemoteViews;
import android.widget.TextClock;
import android.widget.TextView;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

/** Framework-only device tests of actual RemoteViews inflation and clock legibility. */
public final class WidgetInstrumentation extends Instrumentation {
    private static final String[] PROVIDERS = {
        "CompactClockWidgetProvider", "VerticalClockWidgetProvider", "DarkClockWidgetProvider", "StripClockWidgetProvider"
    };
    private static final String[] CLOCK_IDS = {"clock_china", "clock_finland", "clock_eastern"};
    private static final String[] DATE_IDS = {"date_china", "date_finland", "date_eastern"};
    private final StringBuilder report = new StringBuilder();
    private int checks;
    private Throwable failure;

    @Override public void onCreate(Bundle arguments) {
        super.onCreate(arguments);
        start();
    }

    @Override public void onStart() {
        try {
            runOnMainSync(() -> {
                try {
                    ClockCity[] selected=TimeEngine.selection();
                    try{
                        TimeEngine.select(TimeEngine.defaults());
                        verifyWidgets(getTargetContext());
                        verifyRebinding(getTargetContext());
                    }finally{TimeEngine.select(selected);}
                }
                catch (Throwable error) { failure = error; }
            });
        } catch (Throwable error) { failure = error; }
        Bundle result = new Bundle();
        if (failure == null) {
            result.putString("stream", "\nPASS: " + checks + " device widget assertions\n" + report);
            result.putInt("passed", checks);
            finish(Activity.RESULT_OK, result);
        } else {
            result.putString("stream", "\nFAIL after " + checks + " assertions: " + failure + "\n" + report);
            result.putString("failure", failure.toString());
            result.putInt("passed", checks);
            finish(Activity.RESULT_CANCELED, result);
        }
    }

    private void check(boolean condition, String description) {
        if (!condition) throw new AssertionError(description);
        checks++;
    }

    private void verifyWidgets(Context context) {
        AppWidgetManager manager = AppWidgetManager.getInstance(context);
        List<AppWidgetProviderInfo> providers = manager
            .getInstalledProvidersForPackage(context.getPackageName(), null);
        check(providers.size() == 8, "The installed app must preserve four clock styles and add four workspace styles; got " + providers.size());
        AppWidgetProviderInfo[] metadata = new AppWidgetProviderInfo[PROVIDERS.length];
        for (int style = 0; style < PROVIDERS.length; style++) {
            String component = context.getPackageName() + "." + PROVIDERS[style];
            AppWidgetProviderInfo provider = null;
            for (AppWidgetProviderInfo info : providers)
                if (info.provider.getClassName().equals(component)) provider = info;
            check(provider != null, "Missing installed widget provider " + component);
            metadata[style] = provider;
            int minWidth = provider.minResizeWidth > 0 ? provider.minResizeWidth : provider.minWidth;
            int minHeight = provider.minResizeHeight > 0 ? provider.minResizeHeight : provider.minHeight;
            check(minWidth > 0 && minHeight > 0, "Widget minimum dimensions must be declared for " + component);
            if (style == WidgetRenderer.STRIP) {
                // 40dp is the legacy one-cell hint, not the height the launcher actually renders.
                int legacyCellHint = dp(context, 40);
                check(Math.abs(provider.minHeight - legacyCellHint) <= 1,
                    "The strip must declare a legacy one-row 40dp height hint.");
                check(Math.abs(provider.minResizeHeight - legacyCellHint) <= 1,
                    "The strip resize hint must permit a legacy one-row allocation.");
                if (Build.VERSION.SDK_INT >= 31)
                    check(provider.targetCellHeight == 1, "The strip target must remain one launcher row.");
                minHeight = Math.max(minHeight, stripContentMinimum(context));
            }
            verifyAtSize(context, style, minWidth, minHeight,
                style == WidgetRenderer.STRIP ? "content minimum" : "minimum");
            int normalWidth = Math.max(minWidth, provider.minWidth);
            int normalHeight = Math.max(minHeight, provider.minHeight);
            if (normalWidth != minWidth || normalHeight != minHeight)
                verifyAtSize(context, style, normalWidth, normalHeight,
                    style == WidgetRenderer.STRIP ? "default content bounds" : "default");
        }
        verifyStripHostBounds(context, manager, metadata[WidgetRenderer.STRIP]);
    }

    private void verifyRebinding(Context context) {
        ClockDirectory directory=CityPreferences.directory(context);
        check(directory.available.size()>400,"Real APK must include the offline catalogue");
        java.time.Instant reference=java.time.Instant.parse("2026-12-13T10:00:00Z");
        for(String expected:new String[]{"cuhav|-4","caedm|-6","macas|0","globy|-2","aqcas|8","aqvos|5"}){
            String[] entry=expected.split("\\|");
            ClockCity probe=directory.city(entry[0]);
            int hours=Integer.parseInt(entry[1]);
            check(probe.at(reference).getOffset().getTotalSeconds()==hours*3600,"Real APK rules must include policy changes for "+entry[0]);
            check(java.util.TimeZone.getTimeZone(probe.launcherZone(reference)).getOffset(reference.toEpochMilli())==hours*3600000,"Launcher and in-app times agree for "+entry[0]);
        }
        for(int style=0;style<4;style++){
            TimeEngine.select(TimeEngine.defaults());
            FrameLayout host=new FrameLayout(context);
            View clock=WidgetRenderer.create(context,style).apply(context,host);
            host.addView(clock,new FrameLayout.LayoutParams(-1,-1));
            int width=dp(context,style==1?130:220);
            int height=dp(context,new int[]{110,270,195,66}[style]);
            layout(host,width,height);
            for(String keys:new String[]{"cnsha|sgsin|china","arbue|npktm|usnyc","usnyc|jptyo|gblon","finland|china|western","caedm|cuhav|macas","china|finland|western"}){
                TimeEngine.select(directory.decode(keys));
                WidgetRenderer.create(context,style).reapply(context,clock);
                layout(host,width,height);
                for(int i=0;i<3;i++){
                    String id=(style==WidgetRenderer.COMPACT?new String[]{"compact_city_china","compact_city_finland","compact_city_eastern"}:
                        new String[]{"clock_city_first","clock_city_second","clock_city_third"})[i];
                    TextView label=(TextView)find(context,clock,id);
                    ClockCity city=TimeEngine.city(i);
                    check(city.label().contentEquals(label.getContentDescription()),"Accessible city must follow the selected place");
                    String caption=label.getText().toString();
                    check(caption.contains(city.name)||caption.equals(city.shortName)||(style==WidgetRenderer.STRIP&&TimeEngine.isDefault()&&caption.equals(city.region))||(style==WidgetRenderer.STRIP&&caption.endsWith("…")&&caption.length()>=3&&city.shortName.startsWith(caption.substring(0,caption.length()-1))),"Old city text survived RemoteViews.reapply: "+caption);
                    check(label.getLineCount()==1 && label.getLayout().getEllipsisCount(0)==0 &&
                        label.getPaint().measureText(caption)<=label.getWidth()-label.getCompoundPaddingLeft()-label.getCompoundPaddingRight()+1f,
                        "City overflows its slot in style "+style+": "+caption);
                    TextClock time=(TextClock)find(context,clock,CLOCK_IDS[i]);
                    TextClock date=(TextClock)find(context,clock,DATE_IDS[i]);
                    String displayZone=city.launcherZone(java.time.Instant.now());
                    check(displayZone.equals(time.getTimeZone())&&displayZone.equals(date.getTimeZone()),"Clock and date must change together");
                    long timestamp=System.currentTimeMillis();
                    check(java.util.TimeZone.getTimeZone(displayZone).getOffset(timestamp)==city.at(java.time.Instant.ofEpochMilli(timestamp)).getOffset().getTotalSeconds()*1000,"Native clock follows effective rules on legacy systems");
                    assertFits(time,style,"edited cities","reapplied");
                    if(style==WidgetRenderer.COMPACT)check(date.getText().toString().contains(TimeEngine.utcOffset(city.rules().getOffset(java.time.Instant.now()))),"UTC suffix must follow new city");
                }
            }
        }
        report.append("Verified default, equal-offset, long-name and reordered cities on all four existing clock layouts.\n");
    }

    private static int stripContentMinimum(Context context) { return dp(context, 66); }

    private static int dp(Context context, float value) {
        return Math.round(value * context.getResources().getDisplayMetrics().density);
    }

    private void verifyStripHostBounds(Context context, AppWidgetManager manager, AppWidgetProviderInfo provider) {
        int[] ids = manager.getAppWidgetIds(provider.provider);
        if (ids.length == 0) {
            report.append("No bound strip instances: declared one-row hints and 66dp content floor verified; actual launcher bounds require a pinned instance.\n");
            return;
        }
        for (int id : ids) {
            Bundle options = manager.getAppWidgetOptions(id);
            Set<String> verified = new HashSet<>();
            if (Build.VERSION.SDK_INT >= 31) {
                ArrayList<SizeF> sizes = options.getParcelableArrayList(AppWidgetManager.OPTION_APPWIDGET_SIZES);
                if (sizes != null) for (SizeF size : sizes) {
                    check(size != null && size.getWidth() > 0 && size.getHeight() > 0,
                        "Bound strip " + id + " must report positive host sizes.");
                    verifyHostSize(context, id, size.getWidth(), size.getHeight(), "host size", verified);
                }
            }
            if (verified.isEmpty()) {
                int minWidth = options.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_WIDTH);
                int maxWidth = options.getInt(AppWidgetManager.OPTION_APPWIDGET_MAX_WIDTH);
                int minHeight = options.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT);
                int maxHeight = options.getInt(AppWidgetManager.OPTION_APPWIDGET_MAX_HEIGHT);
                check(minWidth > 0 && maxWidth > 0 && minHeight > 0 && maxHeight > 0,
                    "Bound strip " + id + " must expose usable launcher size bounds.");
                // Legacy ranges describe portrait and landscape, rather than a single grid count.
                verifyHostSize(context, id, minWidth, maxHeight, "host portrait bounds", verified);
                verifyHostSize(context, id, maxWidth, minHeight, "host landscape bounds", verified);
            }
        }
    }

    private void verifyHostSize(Context context, int widgetId, float widthDp, float heightDp,
        String source, Set<String> verified) {
        int width = dp(context, widthDp), height = dp(context, heightDp);
        if (!verified.add(width + "x" + height)) return;
        // Deliberately no 66dp floor here: a real host allocation must pass at its reported size.
        verifyAtSize(context, WidgetRenderer.STRIP, width, height,
            source + " widget " + widgetId);
    }

    private static boolean isBold(Typeface face) {
        return face != null && (face.isBold() || (Build.VERSION.SDK_INT >= 28 && face.getWeight() >= 600));
    }

    private View find(Context context, View root, String idName) {
        int id = context.getResources().getIdentifier(idName, "id", context.getPackageName());
        check(id != 0, "The widget must have a resource ID for " + idName);
        View view = root.findViewById(id);
        check(view != null, "The inflated widget must contain " + idName);
        return view;
    }

    private void verifyAtSize(Context context, int style, int width, int height, String sizeName) {
        RemoteViews remoteViews = WidgetRenderer.create(context, style);
        check(remoteViews != null, "WidgetRenderer must supply RemoteViews for style " + style);
        FrameLayout host = new FrameLayout(context);
        // This traverses the platform RemoteViews inflater, rejecting unsupported view classes/setters.
        View widget = remoteViews.apply(context, host);
        host.addView(widget, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
        layout(host, width, height);
        String visibleText = allText(widget);
        check(!visibleText.contains("美东") && !visibleText.contains("美国东部") && !visibleText.contains("纽约")
            && !visibleText.contains("New York") && !visibleText.contains("NewYork") && !visibleText.contains("New_York"),
            "The widget must label the third region as Western rather than Eastern");
        for (int zone = 0; zone < 3; zone++) {
            check(visibleText.contains(TimeEngine.city(zone).region) || visibleText.contains(TimeEngine.city(zone).name),
                "Widget style " + style + " must identify " + TimeEngine.city(zone).region);
            View clockView = find(context, widget, CLOCK_IDS[zone]);
            View dateView = find(context, widget, DATE_IDS[zone]);
            check(clockView instanceof TextClock, "Time must use a native live TextClock: " + CLOCK_IDS[zone]);
            check(dateView instanceof TextClock, "Each local date must also update natively: " + DATE_IDS[zone]);
            TextClock clock = (TextClock)clockView;
            TextClock date = (TextClock)dateView;
            check(TimeEngine.zone(zone).getId().equals(clock.getTimeZone()), "Clock time zone must be fixed to " + TimeEngine.zone(zone).getId());
            check(TimeEngine.zone(zone).getId().equals(date.getTimeZone()), "Date time zone must match its clock: " + TimeEngine.zone(zone).getId());
            String expected = style == WidgetRenderer.COMPACT || style == WidgetRenderer.VERTICAL
                || (style == WidgetRenderer.DARK && zone == 0) ? "HH:mm:ss" : "HH:mm";
            check(expected.contentEquals(clock.getFormat24Hour()), "24-hour format must match style " + style + ": " + CLOCK_IDS[zone]);
            check(expected.contentEquals(clock.getFormat12Hour()), "Widget times must remain unambiguous if the phone uses 12-hour mode");
            check(clock.getText().length() > 0 && date.getText().length() > 0, "Native clocks and dates must render immediately after inflation");
            Typeface face = clock.getTypeface();
            check(isBold(face),
                "Time numerals must use bold or semibold type: " + CLOCK_IDS[zone]);
            if (style == WidgetRenderer.STRIP) {
                check(Math.abs(clock.getHeight() - dp(context, 44)) <= 1,
                    "The unchanged 4x1 strip must retain its 44dp clock area: " + CLOCK_IDS[zone]);
                float previousMaximum = TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_SP, 32,
                    context.getResources().getDisplayMetrics());
                check(Math.abs(clock.getAutoSizeMaxTextSize() - previousMaximum) <= 1f,
                    "The unchanged 4x1 strip must retain its 32sp maximum numeral size: " + CLOCK_IDS[zone]);
            }
            if (style == WidgetRenderer.COMPACT) {
                String metadata = date.getText().toString();
                check(metadata.contains("UTC"), "The three-row clock must show each UTC offset: " + DATE_IDS[zone]);
                check(metadata.contains("标准时") || metadata.contains("夏令时"),
                    "The three-row clock must show each daylight/standard-time state: " + DATE_IDS[zone]);
            }
            assertFits(clock, style, sizeName, "actual");
            assertFits(date, style, sizeName, "date and UTC metadata");
            // Wide valid digits exercise the smaller widget bounds rather than merely today's narrow time.
            clock.setText(expected.equals("HH:mm:ss") ? "23:59:59" : "23:59");
            layout(host, width, height);
            assertFits(clock, style, sizeName, "wide numerals");
        }
        if (style == WidgetRenderer.COMPACT) verifyCompactStructure(context, widget, sizeName);
        float density = context.getResources().getDisplayMetrics().density;
        report.append("style ").append(style).append(' ').append(sizeName).append(' ')
            .append(Math.round(width / density)).append('x').append(Math.round(height / density))
            .append("dp: RemoteViews inflated, three live zones and bold digits fit\n");
    }

    private void verifyCompactStructure(Context context, View widget, String sizeName) {
        Rect previousClock = null;
        for (int zone = 0; zone < 3; zone++) {
            TextClock clock = (TextClock)find(context, widget, CLOCK_IDS[zone]);
            Rect clockBounds = boundsInWidget(widget, clock);
            if (previousClock != null)
                check(previousClock.bottom <= clockBounds.top,
                    "The 4x2 clock must stack China, Finland and Western time in three non-overlapping rows at " + sizeName);
            previousClock = clockBounds;
            TextView label = cityLabel(widget, zone);
            check(label != null, "Each 4x2 row must retain a city label: " + TimeEngine.city(zone).region);
            check(label.getLayout() != null && clock.getLayout() != null,
                "The city label and clock must have a measured text layout");
            Rect labelBounds = boundsInWidget(widget, label);
            float labelRight = labelBounds.left + label.getCompoundPaddingLeft()
                + label.getLayout().getLineRight(0);
            float clockLeft = clockBounds.left + clock.getCompoundPaddingLeft()
                + clock.getLayout().getLineLeft(0);
            check(labelRight <= clockLeft + 1f,
                "The city label must be visibly left of its bold clock: " + TimeEngine.city(zone).region);
        }
        report.append("4x2 ").append(sizeName).append(": three vertical rows, city labels left of seconds clocks, UTC and season metadata present\n");
    }

    private static Rect boundsInWidget(View root, View descendant) {
        Rect bounds = new Rect(0, 0, descendant.getWidth(), descendant.getHeight());
        ((ViewGroup)root).offsetDescendantRectToMyCoords(descendant, bounds);
        return bounds;
    }

    private static TextView cityLabel(View root, int zone) {
        if (root instanceof TextView && !(root instanceof TextClock)) {
            TextView text = (TextView)root;
            String value = text.getText().toString();
            if (value.contains(TimeEngine.city(zone).region) || value.contains(TimeEngine.city(zone).name)) return text;
        }
        if (root instanceof ViewGroup) {
            ViewGroup parent = (ViewGroup)root;
            for (int i = 0; i < parent.getChildCount(); i++) {
                TextView candidate = cityLabel(parent.getChildAt(i), zone);
                if (candidate != null) return candidate;
            }
        }
        return null;
    }

    private void assertFits(TextClock clock, int style, String sizeName, String sample) {
        int contentWidth = clock.getWidth() - clock.getCompoundPaddingLeft() - clock.getCompoundPaddingRight();
        int contentHeight = clock.getHeight() - clock.getCompoundPaddingTop() - clock.getCompoundPaddingBottom();
        Paint.FontMetrics metrics = clock.getPaint().getFontMetrics();
        float textWidth = clock.getPaint().measureText(clock.getText().toString());
        float textHeight = metrics.descent - metrics.ascent;
        check(contentWidth > 0 && contentHeight > 0, "Style " + style + " " + sizeName + " clock must have positive bounds");
        check(textWidth <= contentWidth + 1f, "Style " + style + " " + sizeName + " " + sample + " width clipped: " + textWidth + ">" + contentWidth);
        check(textHeight <= contentHeight + 1f, "Style " + style + " " + sizeName + " " + sample + " height clipped: " + textHeight + ">" + contentHeight);
        check(clock.getLineCount() <= 1, "Widget clock numerals must remain on one line");
    }

    private static void layout(View view, int width, int height) {
        view.measure(View.MeasureSpec.makeMeasureSpec(width, View.MeasureSpec.EXACTLY), View.MeasureSpec.makeMeasureSpec(height, View.MeasureSpec.EXACTLY));
        view.layout(0, 0, width, height);
    }

    private static String allText(View view) {
        StringBuilder text = new StringBuilder();
        if (view instanceof TextView) text.append(((TextView)view).getText()).append('\n');
        if (view instanceof ViewGroup) {
            ViewGroup group = (ViewGroup)view;
            for (int i = 0; i < group.getChildCount(); i++) text.append(allText(group.getChildAt(i)));
        }
        return text.toString();
    }
}
