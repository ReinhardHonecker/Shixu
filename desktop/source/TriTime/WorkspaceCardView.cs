using System;
using System.Collections.Generic;

namespace TriTime
{
    // UI snapshot: private planner content never leaves the local process.
    internal sealed class WorkspaceCardView
    {
        internal string PlanName,Countdown,StageSummary,PrimaryAction,AgendaHeading,AgendaFooter,Warning,StaticKey;
        internal bool IsBreak;
        internal bool Upcoming;
        internal bool AgendaExpanded;
        internal int TotalRows;
        internal bool CanToggleAgenda {get{return TotalRows>2 || AgendaExpanded;}}
        internal string AgendaToggleText {get{return AgendaExpanded?"收起":"展开至"+Math.Min(5,TotalRows)+"条";}}
        internal double Progress;
        internal PlannerAgendaItem[] Rows=new PlannerAgendaItem[0];
        internal readonly HashSet<DateTime> MarkedDays=new HashSet<DateTime>();
    }
}
