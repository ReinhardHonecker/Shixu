package com.tritime.app;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

/**
 * 纯 Java 的半开区间时间条分车道算法，供原生 Android 日程时间条使用。
 *
 * <p>输入为同一天内的若干半开区间 {@code [start, end)}（单位为分钟，{@code 0 <= start < end <= 1440}）。
 * 输出与输入相同的行序，每行两个整数：{@code {lane0based, groupLaneCount}}。
 * 调用方据此决定时间条在横向上的位置：组内车道号决定列，组峰值车道数决定该组总宽度。</p>
 *
 * <p>规则：</p>
 * <ul>
 *   <li>区间为半开区间，尾首相接（前一个的 {@code end} 等于后一个的 {@code start}）不算冲突；</li>
 *   <li>按 {@code start} 升序、再按 {@code end} 升序、最后按原 ordinal 升序做稳定排序后，
 *       依次为每个区间分配当前组内最低的可用车道；</li>
 *   <li>通过重叠关系（直接或间接）连通起来的区间构成一个组，组内所有区间共享该组的峰值车道数；</li>
 *   <li>已结束的连通组不影响后续组的车道数，每个组的车道号从 0 重新开始。</li>
 * </ul>
 *
 * <p>本类无状态、线程安全，且不会修改传入的数组。</p>
 */
public final class TimelineLayout {

    /** 一天的分钟数，区间上界（不含）。 */
    private static final int DAY_MINUTES = 1440;

    private TimelineLayout() {
        // 工具类，禁止实例化。
    }

    /**
     * 为同一天的半开区间分配车道。
     *
     * @param starts 各区间起始分钟（含），非 null，且与 {@code ends} 等长
     * @param ends   各区间结束分钟（不含），非 null，且与 {@code starts} 等长
     * @return 与输入行数相同的二维数组，{@code result[i] = {lane, groupLaneCount}}；
     *         空输入返回 0 行
     * @throws IllegalArgumentException 数组为 null、长度不一致，或存在不满足
     *                                  {@code 0 <= start < end <= 1440} 的区间
     */
    public static int[][] assign(int[] starts, int[] ends) {
        if (starts == null || ends == null) {
            throw new IllegalArgumentException("starts and ends must not be null");
        }
        if (starts.length != ends.length) {
            throw new IllegalArgumentException(
                    "starts and ends must have the same length: " + starts.length + " vs " + ends.length);
        }

        final int n = starts.length;
        for (int i = 0; i < n; i++) {
            final int s = starts[i];
            final int e = ends[i];
            if (s < 0 || s >= e || e > DAY_MINUTES) {
                throw new IllegalArgumentException(
                        "invalid interval at index " + i + ": [" + s + ", " + e + ")");
            }
        }

        final int[][] result = new int[n][2];
        if (n == 0) {
            return result;
        }

        // 稳定排序：start 升序 -> end 升序 -> 原 ordinal 升序。
        final Integer[] order = new Integer[n];
        for (int i = 0; i < n; i++) {
            order[i] = i;
        }
        Arrays.sort(order, (a, b) -> {
            int c = Integer.compare(starts[a], starts[b]);
            if (c != 0) {
                return c;
            }
            c = Integer.compare(ends[a], ends[b]);
            if (c != 0) {
                return c;
            }
            return Integer.compare(a, b);
        });

        // 当前连通组的信息。laneEnds[l] 表示第 l 条车道在当前组内已占用到的结束时刻。
        final List<Integer> groupMembers = new ArrayList<>();
        final int[] laneEnds = new int[n];
        int laneCount = 0;
        int groupMaxEnd = -1;

        for (int k = 0; k < n; k++) {
            final int idx = order[k];
            final int s = starts[idx];
            final int e = ends[idx];

            // 排序后出现 start >= 组内最大结束时刻，说明与当前组的所有区间都不重叠（相接也不算），
            // 该连通组已结束：结算组峰值车道数，并让后续组从 0 号车道重新开始。
            if (!groupMembers.isEmpty() && s >= groupMaxEnd) {
                closeGroup(result, groupMembers, laneCount);
                groupMembers.clear();
                laneCount = 0;
                groupMaxEnd = -1;
            }

            // 找当前组内最低的可用车道（该车道上一区间的 end <= 当前 start 即可复用）。
            int lane = -1;
            for (int l = 0; l < laneCount; l++) {
                if (laneEnds[l] <= s) {
                    lane = l;
                    break;
                }
            }
            if (lane < 0) {
                lane = laneCount;
                laneCount++;
            }
            laneEnds[lane] = e;

            result[idx][0] = lane;
            groupMembers.add(idx);
            if (e > groupMaxEnd) {
                groupMaxEnd = e;
            }
        }

        closeGroup(result, groupMembers, laneCount);
        return result;
    }

    /** 把当前组的峰值车道数写回组内所有区间。 */
    private static void closeGroup(int[][] result, List<Integer> members, int laneCount) {
        for (int i = 0, size = members.size(); i < size; i++) {
            result[members.get(i)][1] = laneCount;
        }
    }
}
