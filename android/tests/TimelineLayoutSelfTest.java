package com.tritime.app;

import java.util.Arrays;
import java.util.Random;

/** Independent overlap-graph and peak-occupancy checks, not a copy of the lane allocator. */
public final class TimelineLayoutSelfTest {
    private static int checks;
    private static void check(boolean value,String message) {
        if(!value)throw new AssertionError(message);
        checks++;
    }
    private static boolean overlaps(int as,int ae,int bs,int be) {return as<be && bs<ae;}
    private static void invalid(int[] starts,int[] ends) {
        boolean failed=false;
        try {TimelineLayout.assign(starts,ends);} catch(IllegalArgumentException expected) {failed=true;}
        check(failed,"Invalid intervals must be rejected.");
    }
    private static void verify(int[] starts,int[] ends) {
        int[] originalStarts=starts.clone(),originalEnds=ends.clone();
        int[][] result=TimelineLayout.assign(starts,ends);
        check(Arrays.equals(starts,originalStarts) && Arrays.equals(ends,originalEnds),"Input arrays must remain unchanged.");
        check(result!=null && result.length==starts.length,"One result must exist for each input ordinal.");
        int[] component=new int[starts.length];Arrays.fill(component,-1);
        int componentCount=0;
        for(int root=0;root<starts.length;root++) {
            if(component[root]>=0)continue;
            component[root]=componentCount;
            boolean changed=true;
            while(changed) {
                changed=false;
                for(int i=0;i<starts.length;i++) if(component[i]==componentCount)
                    for(int j=0;j<starts.length;j++) if(component[j]<0 && overlaps(starts[i],ends[i],starts[j],ends[j])) {
                        component[j]=componentCount;changed=true;
                    }
            }
            componentCount++;
        }
        for(int group=0;group<componentCount;group++) {
            int peak=0;
            for(int point=0;point<starts.length;point++) if(component[point]==group) {
                int occupancy=0;
                for(int item=0;item<starts.length;item++)
                    if(component[item]==group && starts[item]<=starts[point] && starts[point]<ends[item])occupancy++;
                peak=Math.max(peak,occupancy);
            }
            for(int item=0;item<starts.length;item++) if(component[item]==group) {
                check(result[item]!=null && result[item].length==2,"A result row is {lane, group width}.");
                check(result[item][1]==peak,"Connected overlap groups share their independently computed peak width.");
                check(result[item][0]>=0 && result[item][0]<peak,"A lane must fit inside its group's peak width.");
            }
        }
        for(int i=0;i<starts.length;i++)for(int j=i+1;j<starts.length;j++)
            if(overlaps(starts[i],ends[i],starts[j],ends[j]))
                check(result[i][0]!=result[j][0],"Overlapping intervals cannot occupy the same lane.");
    }
    private static void exact(int[] starts,int[] ends,int[][] expected) {
        check(Arrays.deepEquals(TimelineLayout.assign(starts,ends),expected),"Deterministic lane allocation differs from the required ordering.");
        verify(starts,ends);
    }
    public static void main(String[] args) {
        invalid(null,new int[0]);invalid(new int[0],null);invalid(new int[]{0},new int[0]);
        invalid(new int[]{-1},new int[]{1});invalid(new int[]{1},new int[]{1});
        invalid(new int[]{2},new int[]{1});invalid(new int[]{0},new int[]{1441});invalid(new int[]{1440},new int[]{1440});
        verify(new int[0],new int[0]);
        exact(new int[]{0},new int[]{1440},new int[][]{{0,1}});
        exact(new int[]{0,10,20},new int[]{10,20,30},new int[][]{{0,1},{0,1},{0,1}});
        exact(new int[]{0,10,25},new int[]{20,30,40},new int[][]{{0,2},{1,2},{0,2}});
        exact(new int[]{60,60,70},new int[]{120,90,100},new int[][]{{1,3},{0,3},{2,3}});
        exact(new int[]{5,5,5},new int[]{10,10,10},new int[][]{{0,3},{1,3},{2,3}});
        exact(new int[]{30,0,5,12},new int[]{40,10,20,21},new int[][]{{0,1},{0,2},{1,2},{0,2}});
        Random random=new Random(0x51A7E2026L);
        for(int trial=0;trial<1800;trial++) {
            int n=random.nextInt(31);int[] starts=new int[n],ends=new int[n];
            for(int i=0;i<n;i++) {
                starts[i]=random.nextInt(1440);
                ends[i]=starts[i]+1+random.nextInt(1440-starts[i]);
            }
            verify(starts,ends);
        }
        System.out.println("PASS: "+checks+" timeline graph/peak/ordering assertions across 1800 random cases.");
    }
}
