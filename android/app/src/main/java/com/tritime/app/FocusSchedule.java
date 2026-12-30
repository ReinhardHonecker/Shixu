package com.tritime.app;

/** Process-local knowledge only. After process death re-establish the one PendingIntent
 * from the durable timer checkpoint, even if the previous registration was lost. */
final class FocusSchedule {
    static final int KEEP=0,CANCEL=1,EXACT=2,INEXACT=3;
    private static final long UNKNOWN=Long.MIN_VALUE;
    private long scheduledAt=UNKNOWN;
    private boolean exact;

    int decide(long at,boolean precise){
        if(at<0)return scheduledAt==-1?KEEP:CANCEL;
        if(at==scheduledAt && precise==exact)return KEEP;
        return precise?EXACT:INEXACT;
    }
    void applied(long at,boolean precise){scheduledAt=at;exact=at>=0 && precise;}
    void delivered(long now){
        // A cold process may already have armed the next phase during restore.
        // A stale broadcast cannot consume that newer deadline.
        if(scheduledAt>=0 && scheduledAt<=now)invalidate();
    }
    void invalidate(){scheduledAt=UNKNOWN;}
}
