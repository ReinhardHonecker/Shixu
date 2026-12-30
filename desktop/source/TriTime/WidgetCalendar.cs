using System;

namespace TriTime
{
    /// <summary>Date-only calendar state. The caller supplies today in the chosen time zone.</summary>
    internal sealed class WidgetCalendar
    {
        private static readonly DateTime MinimumDate = new DateTime(1900, 1, 1);
        private static readonly DateTime MaximumDate = new DateTime(2100, 12, 31);
        private DateTime _today;
        private DateTime _selectedDate;
        private DateTime _displayMonth;
        private DateTime[] _days;

        internal WidgetCalendar(DateTime today)
        {
            _today = ClampDate(today);
            _selectedDate = _today;
            SetMonth(_today);
        }

        internal DateTime DisplayMonth { get { return _displayMonth; } }
        internal DateTime Today { get { return _today; } }
        internal DateTime SelectedDate { get { return _selectedDate; } }
        internal DateTime StartDate { get { return _days[0]; } }
        internal DateTime[] Days { get { return (DateTime[])_days.Clone(); } }

        internal void SetToday(DateTime today)
        {
            bool followMonth = SameMonth(_displayMonth, _today);
            bool followSelection = _selectedDate == _today;
            _today = ClampDate(today);
            if (followSelection) _selectedDate = _today;
            if (followMonth) SetMonth(_today);
        }

        internal void MoveMonth(int delta)
        {
            // A long month index avoids AddMonths overflow for arbitrary navigation input.
            long month = (long)_displayMonth.Year * 12 + _displayMonth.Month - 1 + (long)delta;
            long minimumMonth = (long)MinimumDate.Year * 12;
            long maximumMonth = (long)MaximumDate.Year * 12 + 11;
            month = Math.Max(minimumMonth, Math.Min(maximumMonth, month));
            SetMonth(new DateTime((int)(month / 12), (int)(month % 12) + 1, 1));
        }

        internal void GoToToday()
        {
            _selectedDate = _today;
            SetMonth(_today);
        }

        internal void SelectDate(DateTime date)
        {
            _selectedDate = ClampDate(date);
            SetMonth(_selectedDate);
        }

        internal void MoveSelection(int days)
        {
            int minimumOffset = (MinimumDate - _selectedDate).Days;
            int maximumOffset = (MaximumDate - _selectedDate).Days;
            int safeOffset = Math.Max(minimumOffset, Math.Min(maximumOffset, days));
            SelectDate(_selectedDate.AddDays(safeOffset));
        }

        private void SetMonth(DateTime date)
        {
            DateTime month = new DateTime(date.Year, date.Month, 1);
            if (_days != null && month == _displayMonth) return;
            _displayMonth = month;
            int precedingDays = ((int)month.DayOfWeek + 6) % 7;
            DateTime first = month.AddDays(-precedingDays);
            _days = new DateTime[42];
            for (int i = 0; i < _days.Length; i++) _days[i] = first.AddDays(i);
        }

        private static bool SameMonth(DateTime first, DateTime second)
        {
            return first.Year == second.Year && first.Month == second.Month;
        }

        private static DateTime ClampDate(DateTime date)
        {
            DateTime value = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified);
            if (value < MinimumDate) return MinimumDate;
            if (value > MaximumDate) return MaximumDate;
            return value;
        }
    }
}
