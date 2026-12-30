package com.tritime.app;

import java.util.Random;

/** Monotonic timer checks with synthetic timestamps; no real waiting or Android context. */
public final class FocusEngineSelfTest {
    private static int checks;
    private static void check(boolean value,String message){if(!value)throw new AssertionError(message);checks++;}
    private static void invalid(Runnable action){boolean failed=false;try{action.run();}catch(IllegalArgumentException expected){failed=true;}check(failed,"Invalid focus input must fail before becoming the active plan.");}
    private static FocusEngine.State copy(FocusEngine.State s){FocusEngine.State x=new FocusEngine.State();x.name=s.name;x.sequence=s.sequence;x.status=s.status;x.stageIndex=s.stageIndex;x.bootCount=s.bootCount;x.remainingMillis=s.remainingMillis;x.anchorElapsed=s.anchorElapsed;return x;}
    private static void controls(){
        FocusEngine f=new FocusEngine();FocusEngine.Snapshot s=f.snapshot(0);
        check(s.status==FocusEngine.IDLE&&!s.running&&s.remainingMillis==1500000,"A fresh timer is idle at the standard 25-minute first stage.");
        f.configure("  合成计划  ",75,25,5);s=f.snapshot(0);
        check(s.name.equals("合成计划")&&s.sequence.equals("W25,B5,W25,B5,W15")&&s.stageCount==5,"Total minutes include rests and trim the final work stage.");
        f.skip(0);check(f.snapshot(0).status==FocusEngine.IDLE,"Skipping an idle plan does not begin a session.");
        f.toggle(10000);s=f.snapshot(70000);check(s.running&&s.remainingMillis==1440000&&s.elapsedMillis==60000,"A running stage follows elapsed monotonic time.");
        f.toggle(70000);check(f.snapshot(500000).status==FocusEngine.PAUSED&&f.snapshot(500000).remainingMillis==1440000,"Paused stages do not consume hidden elapsed time.");
        f.toggle(500000);s=f.snapshot(560000);check(s.running&&s.remainingMillis==1380000,"Resume continues the saved remainder.");
        f.toggle(560000);f.skip(560000);s=f.snapshot(900000);check(s.status==FocusEngine.PAUSED&&s.stageIndex==1&&s.remainingMillis==300000,"Skipping while paused selects the next full stage without resuming it.");
        f.reset(900000);s=f.snapshot(900000);check(s.status==FocusEngine.IDLE&&s.stageIndex==0&&s.remainingMillis==1500000,"Reset returns to the first full stage.");
        f.configure("零休息",75,25,0);check(f.snapshot(0).sequence.equals("W25,W25,W25"),"Zero rest produces no zero-duration or break stages.");
        f.configure("短计划",3,1,1);f.toggle(1000);
        s=f.snapshot(61000);check(s.stageIndex==1&&s.label.equals("休息")&&s.remainingMillis==60000,"An exact first-stage boundary begins the full rest stage.");
        s=f.snapshot(181000);check(s.status==FocusEngine.COMPLETED&&!s.running&&s.remainingMillis==0&&s.progress==1,"Crossing several stages completes the plan and clamps remaining time.");
        f.skip(200000);check(f.snapshot(200000).status==FocusEngine.COMPLETED,"Skip cannot revive a completed session.");
        f.toggle(200000);check(f.snapshot(200000).running&&f.snapshot(200000).stageIndex==0,"Explicit start after completion begins a new session.");
        f.configure("边界暂停",1,1,0);f.toggle(100);f.toggle(60100);check(f.snapshot(60100).status==FocusEngine.COMPLETED,"A pause click at natural completion cannot accidentally restart the plan.");
        f.configure("回退",5,5,0);f.toggle(20000);s=f.snapshot(10000);check(s.status==FocusEngine.PAUSED&&s.remainingMillis==300000,"Clock regression pauses safely instead of extending or consuming a stage.");
        check(FocusEngine.formatDuration(-1).equals("00:00")&&FocusEngine.formatDuration(0).equals("00:00"),"Formatted negative remaining time is clamped to zero.");
        check(FocusEngine.formatDuration(1).equals("00:01")&&FocusEngine.formatDuration(1001).equals("00:02"),"Remaining milliseconds round up, never show zero prematurely.");
        check(FocusEngine.formatDuration(3600000).equals("1:00:00"),"Long stages retain their hour component.");
        check(FocusEngine.formatDuration(Long.MAX_VALUE).equals("2562047788015:12:56"),"Duration formatting cannot overflow while rounding up a large nonnegative value.");
    }
    private static void restore(){
        FocusEngine original=new FocusEngine();original.configure("存档",3,1,1);original.toggle(100);
        FocusEngine.State state=original.checkpoint(30100,7);FocusEngine restored=new FocusEngine();restored.restore(state,90100,7);FocusEngine.Snapshot s=restored.snapshot(90100);
        check(s.running&&s.stageIndex==1&&s.remainingMillis==30000,"Same-boot process recovery includes background elapsed time across a stage boundary.");
        FocusEngine reboot=new FocusEngine();reboot.restore(state,1000,8);s=reboot.snapshot(1000);check(s.status==FocusEngine.PAUSED&&s.stageIndex==0&&s.remainingMillis==30000,"After reboot the checkpoint resumes paused with its saved remainder.");
        FocusEngine unknownBoot=new FocusEngine();unknownBoot.restore(state,90100,-1);check(unknownBoot.snapshot(90100).status==FocusEngine.PAUSED,"Unknown boot identity never resumes an old running clock automatically.");
        FocusEngine clockBack=new FocusEngine();clockBack.restore(state,100,7);check(clockBack.snapshot(100).status==FocusEngine.PAUSED,"A recovered clock older than its anchor pauses safely.");
        original.toggle(30100);FocusEngine.State paused=original.checkpoint(30100,7);FocusEngine pauseRestore=new FocusEngine();pauseRestore.restore(paused,900000,7);
        check(pauseRestore.snapshot(900000).remainingMillis==30000&&pauseRestore.snapshot(900000).status==FocusEngine.PAUSED,"Restoring a paused checkpoint never subtracts the inactive interval.");
        original.toggle(900000);FocusEngine.State completed=original.checkpoint(2000000,7);FocusEngine done=new FocusEngine();done.restore(completed,2100000,7);
        check(done.snapshot(2100000).status==FocusEngine.COMPLETED,"Completed checkpoints remain completed.");
        invalid(()->new FocusEngine().restore(null,0,1));
        FocusEngine.State bad=copy(state);bad.sequence="W0";FocusEngine.State wrongSequence=bad;invalid(()->new FocusEngine().restore(wrongSequence,0,7));
        bad=copy(state);bad.remainingMillis=60001;FocusEngine.State tooLarge=bad;invalid(()->new FocusEngine().restore(tooLarge,0,7));
        bad=copy(state);bad.status=99;FocusEngine.State unknownStatus=bad;invalid(()->new FocusEngine().restore(unknownStatus,0,7));
        bad=copy(state);bad.stageIndex=99;FocusEngine.State wrongIndex=bad;invalid(()->new FocusEngine().restore(wrongIndex,0,7));
        bad=copy(state);bad.anchorElapsed=-1;FocusEngine.State wrongAnchor=bad;invalid(()->new FocusEngine().restore(wrongAnchor,0,7));
        bad=copy(state);bad.status=FocusEngine.COMPLETED;FocusEngine.State wrongComplete=bad;invalid(()->new FocusEngine().restore(wrongComplete,0,7));
        bad=copy(state);bad.status=FocusEngine.COMPLETED;bad.remainingMillis=0;FocusEngine.State wrongCompleteStage=bad;invalid(()->new FocusEngine().restore(wrongCompleteStage,0,7));
        bad=copy(state);bad.status=FocusEngine.IDLE;FocusEngine.State wrongIdleRemainder=bad;invalid(()->new FocusEngine().restore(wrongIdleRemainder,0,7));
        bad=copy(state);bad.status=FocusEngine.IDLE;bad.stageIndex=1;bad.remainingMillis=60000;FocusEngine.State wrongIdleStage=bad;invalid(()->new FocusEngine().restore(wrongIdleStage,0,7));
        bad=copy(state);bad.remainingMillis=0;FocusEngine.State zeroRunning=bad;invalid(()->new FocusEngine().restore(zeroRunning,0,7));
    }
    private static void validation(){
        FocusEngine f=new FocusEngine();String before=f.snapshot(0).sequence;
        for(int[] p:new int[][]{{0,25,5},{1441,25,5},{60,0,5},{60,241,5},{60,25,-1},{60,25,121}})invalid(()->f.configure("invalid",p[0],p[1],p[2]));
        invalid(()->f.configure(" ",60,25,5));invalid(()->f.configure("x".repeat(121),60,25,5));invalid(()->f.snapshot(-1));invalid(()->f.toggle(-1));invalid(()->f.skip(-1));invalid(()->f.reset(-1));
        check(f.snapshot(0).sequence.equals(before),"Rejected configurations leave the existing plan intact.");
    }
    private static void pendingActions(){
        FocusEngine live=new FocusEngine();
        live.configure("守护进度",2,1,1);live.toggle(100);
        FocusEngine paused=live.copyForAction();paused.toggle(10100);
        check(paused.snapshot(15100).status==FocusEngine.PAUSED&&paused.snapshot(15100).remainingMillis==50000,
            "A candidate pause freezes the correct remainder without a second clock sample.");
        check(live.snapshot(15100).running&&live.snapshot(15100).remainingMillis==45000,
            "Discarding a failed pause leaves the live monotonic anchor intact.");
        FocusEngine skipped=live.copyForAction();skipped.skip(20100);
        check(skipped.snapshot(20100).stageIndex==1&&live.snapshot(20100).stageIndex==0,
            "Skipping on a candidate must not touch the live stage.");
        FocusEngine reset=live.copyForAction();reset.reset(20100);
        reset.configure("替代",5,5,0);
        check(live.snapshot(25100).name.equals("守护进度")&&live.snapshot(25100).remainingMillis==35000,
            "Discarded plan changes leave the active session intact.");
        FocusEngine boundary=live.copyForAction();boundary.toggle(120100);
        check(boundary.snapshot(120100).status==FocusEngine.COMPLETED,"A staged pause at completion must not restart the timer.");
    }
    private static void generatedPlans(){
        Random random=new Random(0xF0C052026L);
        for(int trial=0;trial<250;trial++) {
            int total=1+random.nextInt(360),work=1+random.nextInt(60),rest=random.nextInt(31);FocusEngine f=new FocusEngine();f.configure("合成"+trial,total,work,rest);
            String[] segments=f.snapshot(0).sequence.split(",");long[] boundaries=new long[segments.length];long duration=0;
            for(int i=0;i<segments.length;i++){int minutes=Integer.parseInt(segments[i].substring(1));check(minutes>0,"Generated stages have positive duration.");duration+=minutes*60000L;boundaries[i]=duration;}
            check(duration==total*60000L&&segments[0].startsWith("W"),"The generated plan has exactly the requested total and begins with work.");
            f.toggle(1000);long elapsed=0;
            for(int sample=0;sample<24;sample++) {
                elapsed=Math.min(duration+120000,elapsed+random.nextInt(Math.max(1,(int)(duration/7))));FocusEngine.Snapshot s=f.snapshot(1000+elapsed);
                int expected=0;while(expected+1<boundaries.length&&elapsed>=boundaries[expected])expected++;
                long remaining=elapsed>=duration?0:boundaries[expected]-elapsed;
                check(s.stageIndex==expected,"Independent cumulative boundaries identify the current stage.");
                check(s.remainingMillis==remaining&&s.remainingMillis>=0,"Remaining time follows the entire timeline without drift or negative values.");
                check((s.status==FocusEngine.COMPLETED)==(elapsed>=duration),"Completion follows total elapsed duration.");
                check(s.progress>=0&&s.progress<=1,"Progress remains a bounded fraction.");
            }
        }
    }
    public static void main(String[] args){controls();restore();validation();pendingActions();generatedPlans();System.out.println("PASS: "+checks+" focus plan/control/recovery assertions.");}
}
