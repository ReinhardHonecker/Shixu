package com.tritime.app;

import static com.tritime.app.FocusSchedule.*;

/** No Android dependencies. Simulate one stable boundary across lifecycle events. */
public final class FocusScheduleSelfTest {
    private static int checks;
    private static void check(boolean ok,String message){
        if(!ok)throw new AssertionError(message);
        checks++;
    }
    public static void main(String[] args){
        FocusSchedule alarms=new FocusSchedule();
        check(alarms.decide(-1,false)==CANCEL,"Clear stale registration after a cold start");
        alarms.applied(-1,false);
        check(alarms.decide(-1,true)==KEEP,"A grant cannot start an idle timer");
        FocusEngine engine=new FocusEngine();
        engine.configure("test",3,1,1);
        engine.toggle(5000);
        long due=engine.snapshot(6000).endElapsedRealtime;
        check(due==65000,"First boundary");
        check(alarms.decide(due,false)==INEXACT,"Initial fallback");
        alarms.applied(due,false);
        check(alarms.decide(due,false)==KEEP,"No permission, keep existing fallback");
        check(alarms.decide(due,true)==EXACT,"Access granted");
        check(alarms.decide(due,true)==EXACT,"Unsuccessful installation must remain retryable");
        alarms.applied(due,true);
        check(alarms.decide(engine.snapshot(35000).endElapsedRealtime,true)==KEEP,"Return to app does not postpone or duplicate alarm");
        FocusEngine.State state=engine.checkpoint(40000,4);
        FocusEngine restored=new FocusEngine();
        restored.restore(state,46000,4);
        check(restored.snapshot(46000).endElapsedRealtime==due,"Process restoration keeps the same deadline");
        alarms.invalidate();
        check(alarms.decide(due,false)==INEXACT,"After process loss restore without permission");
        alarms.applied(due,false);
        check(alarms.decide(due,true)==EXACT,"Retry precision");
        alarms.applied(due,true);
        check(alarms.decide(due,false)==INEXACT,"Disable enhanced mode");
        alarms.applied(due,false);
        long second=restored.snapshot(due).endElapsedRealtime;
        check(second==125000 && alarms.decide(second,false)==INEXACT,"Transition once at deadline");
        alarms.applied(second,false);
        alarms.delivered(due);
        check(alarms.decide(second,false)==KEEP,"A late callback cannot discard a newly armed phase");
        alarms.delivered(second);
        check(alarms.decide(second,false)==INEXACT,"A consumed boundary can be registered again");
        alarms.applied(second,false);
        check(alarms.decide(second,false)==KEEP,"Same stage twice");
        restored.toggle(68000);
        check(!restored.snapshot(68000).running && alarms.decide(-1,false)==CANCEL,"Pause cancels boundary");
        alarms.applied(-1,false);
        check(alarms.decide(-1,true)==KEEP,"A delayed grant cannot resume");
        restored.toggle(71000);
        long resumed=restored.snapshot(71000).endElapsedRealtime;
        check(resumed==128000 && alarms.decide(resumed,true)==EXACT,"Resume uses remaining duration");
        alarms.applied(resumed,true);
        FocusEngine reboot=new FocusEngine();
        reboot.restore(restored.checkpoint(72000,4),600,5);
        check(!reboot.snapshot(600).running && alarms.decide(-1,false)==CANCEL,"Reboot must pause");
        System.out.println("PASS: "+checks+" focus scheduling assertions.");
    }
}
