using System;
using System.Collections.Generic;

namespace TriTime
{
    internal sealed class DayTimelineSpan
    {
        internal int SourceIndex;
        internal double StartMinute, EndMinute;
    }
    internal sealed class DayTimelinePlacement
    {
        internal int SourceIndex, Lane, LaneCount;
    }
    internal static class DayTimelineLayout
    {
        /// <summary>
        /// Arranges half-open minute intervals [StartMinute, EndMinute) into lanes.
        /// Intervals are ordered by StartMinute, then EndMinute, then the original input ordinal.
        /// Touching intervals do not overlap, so each connected overlap group is
        /// laid out with the minimum number of lanes; every placement in a group
        /// receives that group's maximum lane count.
        /// The returned list follows the sorted order described above, and the
        /// input list and its items are never modified.
        /// </summary>
        /// <exception cref="ArgumentNullException">spans is null.</exception>
        /// <exception cref="ArgumentException">An item is null, an interval is invalid, or SourceIndex values are duplicated.</exception>
        internal static IList<DayTimelinePlacement> Arrange(IList<DayTimelineSpan> spans)
        {
            if (spans == null)
                throw new ArgumentNullException("spans");

            int count = spans.Count;
            DayTimelineSpan[] ordered = new DayTimelineSpan[count];
            HashSet<int> seenIndices = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                DayTimelineSpan span = spans[i];
                if (span == null)
                    throw new ArgumentException("Timeline spans must not contain null items.", "spans");
                if (double.IsNaN(span.StartMinute) || double.IsInfinity(span.StartMinute) ||
                    double.IsNaN(span.EndMinute) || double.IsInfinity(span.EndMinute))
                    throw new ArgumentException("Timeline span minutes must be finite numbers.", "spans");
                if (span.StartMinute < 0.0 || span.EndMinute > 1440.0)
                    throw new ArgumentException("Timeline span minutes must lie within 0 to 1440.", "spans");
                if (span.StartMinute >= span.EndMinute)
                    throw new ArgumentException("Timeline span start must be less than its end.", "spans");
                if (!seenIndices.Add(span.SourceIndex))
                    throw new ArgumentException("Timeline span SourceIndex values must be unique.", "spans");

                ordered[i] = new DayTimelineSpan();
                ordered[i].SourceIndex = span.SourceIndex;
                ordered[i].StartMinute = span.StartMinute;
                ordered[i].EndMinute = span.EndMinute;
            }

            Dictionary<int,int> ordinals = new Dictionary<int,int>(); for (int i=0;i<count;i++) ordinals.Add(ordered[i].SourceIndex,i);
            Array.Sort(ordered, delegate(DayTimelineSpan left, DayTimelineSpan right) { return CompareSpans(left,right,ordinals); });

            List<DayTimelinePlacement> result = new List<DayTimelinePlacement>(count);
            int groupStart = 0;
            while (groupStart < count)
            {
                double groupEnd = ordered[groupStart].EndMinute;
                int groupStop = groupStart + 1;
                while (groupStop < count && ordered[groupStop].StartMinute < groupEnd)
                {
                    if (ordered[groupStop].EndMinute > groupEnd)
                        groupEnd = ordered[groupStop].EndMinute;
                    groupStop++;
                }

                List<double> laneEnds = new List<double>();
                List<DayTimelinePlacement> groupPlacements = new List<DayTimelinePlacement>();
                for (int i = groupStart; i < groupStop; i++)
                {
                    int lane = -1;
                    for (int candidate = 0; candidate < laneEnds.Count; candidate++)
                    {
                        if (laneEnds[candidate] <= ordered[i].StartMinute)
                        {
                            lane = candidate;
                            break;
                        }
                    }
                    if (lane < 0)
                    {
                        lane = laneEnds.Count;
                        laneEnds.Add(ordered[i].EndMinute);
                    }
                    else
                    {
                        laneEnds[lane] = ordered[i].EndMinute;
                    }

                    DayTimelinePlacement placement = new DayTimelinePlacement();
                    placement.SourceIndex = ordered[i].SourceIndex;
                    placement.Lane = lane;
                    groupPlacements.Add(placement);
                }

                for (int i = 0; i < groupPlacements.Count; i++)
                {
                    groupPlacements[i].LaneCount = laneEnds.Count;
                    result.Add(groupPlacements[i]);
                }

                groupStart = groupStop;
            }

            return result;
        }

        private static int CompareSpans(DayTimelineSpan left, DayTimelineSpan right, Dictionary<int,int> ordinals)
        {
            int comparison = left.StartMinute.CompareTo(right.StartMinute);
            if (comparison != 0)
                return comparison;
            comparison = left.EndMinute.CompareTo(right.EndMinute);
            if (comparison != 0)
                return comparison;
            return ordinals[left.SourceIndex].CompareTo(ordinals[right.SourceIndex]);
        }
    }
}
