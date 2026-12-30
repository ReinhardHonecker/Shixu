package com.tritime.app;

import java.util.ArrayList;
import java.util.List;
import java.util.Locale;

/** Pure monotonic state machine; all callers share one controller-owned instance. */
public final class FocusEngine {
    public static final int IDLE=0,RUNNING=1,PAUSED=2,COMPLETED=3;
    private static final class Stage {boolean rest;int minutes;long duration(){return minutes*60000L;}String label(){return rest?"休息":"专注";}}
    public static final class Snapshot {
        public String name,sequence,label,nextLabel;
        public int status,stageIndex,stageCount;
        public long remainingMillis,elapsedMillis,stageDurationMillis,endElapsedRealtime;
        public boolean running;
        public double progress;
    }
    public static final class State {
        public String name,sequence;
        public int status,stageIndex,bootCount;
        public long remainingMillis,anchorElapsed;
    }
    private String name="标准专注",sequence="W25,B5,W25,B5";
    private List<Stage> stages=parse(sequence);
    private int status=IDLE,index;
    private long remaining=stages.get(0).duration(),anchor;
    public FocusEngine(){}
    // Restore intentionally pauses some sessions after a reboot. An in-process
    // action instead needs the exact running anchor, even if BOOT_COUNT is unavailable.
    // Plan changes replace the list; stages are never mutated after parsing.
    private FocusEngine(FocusEngine active){
        name=active.name;sequence=active.sequence;stages=active.stages;
        status=active.status;index=active.index;remaining=active.remaining;anchor=active.anchor;
    }
    FocusEngine copyForAction(){return new FocusEngine(this);}
    public void configure(String planName,int totalMinutes,int workMinutes,int restMinutes){
        if(totalMinutes<1||totalMinutes>1440||workMinutes<1||workMinutes>240||restMinutes<0||restMinutes>120)throw new IllegalArgumentException("总时长应为1–1440分钟，专注1–240分钟，休息0–120分钟");
        String validName=planName==null?"":planName.trim();if(validName.isEmpty()||validName.length()>120)throw new IllegalArgumentException("计划名称为空或过长");
        int left=totalMinutes;StringBuilder generated=new StringBuilder();boolean rest=false;
        while(left>0){int duration=Math.min(left,rest?restMinutes:workMinutes);if(generated.length()>0)generated.append(',');generated.append(rest?'B':'W').append(duration);left-=duration;rest=restMinutes>0&&!rest;}
        List<Stage> next=parse(generated.toString());name=validName;sequence=generated.toString();stages=next;reset(0);
    }
    private static List<Stage> parse(String sequence){
        if(sequence==null||sequence.length()>16000)throw new IllegalArgumentException("专注计划格式无效");String[] pieces=sequence.split(",",-1);if(pieces.length==0||pieces.length>1440)throw new IllegalArgumentException("阶段数量无效");
        List<Stage> result=new ArrayList<>();int total=0;
        for(String piece:pieces){if(!piece.matches("[WB][1-9][0-9]{0,3}"))throw new IllegalArgumentException("专注计划格式无效");Stage stage=new Stage();stage.rest=piece.charAt(0)=='B';stage.minutes=Integer.parseInt(piece.substring(1));total+=stage.minutes;if(stage.minutes>1440||total>1440)throw new IllegalArgumentException("计划超过一天");result.add(stage);}return result;
    }
    public void toggle(long now){
        checkClock(now);boolean wasRunning=status==RUNNING;advance(now);
        if(wasRunning){if(status==RUNNING)status=PAUSED;anchor=now;return;}
        if(status==COMPLETED){index=0;remaining=stages.get(0).duration();}status=RUNNING;anchor=now;
    }
    public void skip(long now){
        checkClock(now);if(status!=RUNNING&&status!=PAUSED)return;advance(now);if(status==COMPLETED)return;
        if(index+1==stages.size()){status=COMPLETED;remaining=0;}else{index++;remaining=stages.get(index).duration();}anchor=now;
    }
    public void reset(long now){checkClock(now);index=0;remaining=stages.get(0).duration();status=IDLE;anchor=now;}
    public Snapshot snapshot(long now){
        checkClock(now);advance(now);Stage stage=stages.get(index);Snapshot x=new Snapshot();x.name=name;x.sequence=sequence;x.status=status;x.stageIndex=index;x.stageCount=stages.size();x.label=stage.label();
        x.nextLabel=index+1<stages.size()?stages.get(index+1).label()+" · "+stages.get(index+1).minutes+" 分钟":"本轮完成";
        x.remainingMillis=remaining;x.stageDurationMillis=stage.duration();x.elapsedMillis=Math.max(0,stage.duration()-remaining);x.running=status==RUNNING;x.endElapsedRealtime=now+remaining;x.progress=status==COMPLETED?1:Math.max(0,Math.min(1,1-(double)remaining/stage.duration()));return x;
    }
    private void advance(long now){
        if(status!=RUNNING)return;
        if(now<anchor){status=PAUSED;anchor=now;return;}
        long elapsed=now-anchor;anchor=now;
        while(elapsed>=remaining){
            elapsed-=remaining;if(index+1>=stages.size()){status=COMPLETED;remaining=0;return;}index++;remaining=stages.get(index).duration();
        }
        remaining-=elapsed;
    }
    private static void checkClock(long now){if(now<0)throw new IllegalArgumentException("单调时间不能为负");}
    public State checkpoint(long now,int bootCount){
        snapshot(now);State x=new State();x.name=name;x.sequence=sequence;x.status=status;x.stageIndex=index;x.remainingMillis=remaining;x.anchorElapsed=now;x.bootCount=bootCount;return x;
    }
    public void restore(State saved,long now,int currentBootCount){
        checkClock(now);if(saved==null)throw new IllegalArgumentException("专注存档为空");List<Stage> parsed=parse(saved.sequence);
        if(saved.name==null||saved.name.trim().isEmpty()||saved.name.length()>120||saved.status<IDLE||saved.status>COMPLETED||saved.stageIndex<0||saved.stageIndex>=parsed.size()||saved.anchorElapsed<0||saved.remainingMillis<0||saved.remainingMillis>parsed.get(saved.stageIndex).duration())throw new IllegalArgumentException("专注存档格式无效");
        if(saved.status==COMPLETED&&(saved.remainingMillis!=0||saved.stageIndex!=parsed.size()-1))throw new IllegalArgumentException("完成存档格式无效");
        if(saved.status==IDLE&&(saved.stageIndex!=0||saved.remainingMillis!=parsed.get(0).duration()))throw new IllegalArgumentException("初始存档格式无效");
        if((saved.status==RUNNING||saved.status==PAUSED)&&saved.remainingMillis==0)throw new IllegalArgumentException("运行存档剩余时间无效");
        name=saved.name;sequence=saved.sequence;stages=parsed;index=saved.stageIndex;status=saved.status;remaining=saved.remainingMillis;anchor=saved.anchorElapsed;
        if(status==RUNNING&&(saved.bootCount<0||currentBootCount<0||saved.bootCount!=currentBootCount||now<anchor)){status=PAUSED;anchor=now;}else advance(now);
    }
    public static String formatDuration(long millis){long nonnegative=Math.max(0,millis),seconds=nonnegative/1000+(nonnegative%1000==0?0:1);return seconds>=3600?String.format(Locale.ROOT,"%d:%02d:%02d",seconds/3600,(seconds/60)%60,seconds%60):String.format(Locale.ROOT,"%02d:%02d",seconds/60,seconds%60);}
}
