using System;
using TriTime;

internal static class CalendarChecks
{
    private static int assertions;

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAIL: " + description);
        assertions++;
    }

    private static void DateEquals(DateTime actual, int year, int month, int day, string description)
    {
        Check(actual == new DateTime(year, month, day), description + ": " + actual.ToString("yyyy-MM-dd"));
    }

    private static int Main()
    {
        try
        {
            WidgetCalendar calendar = new WidgetCalendar(new DateTime(2026, 10, 28, 23, 59, 58, DateTimeKind.Utc));
            DateEquals(calendar.Today, 2026, 10, 28, "Today ignores clock time");
            Check(calendar.Today.Kind == DateTimeKind.Unspecified, "Calendar values do not claim an absolute time zone");
            DateEquals(calendar.SelectedDate, 2026, 10, 28, "Initial selection is today");
            DateEquals(calendar.DisplayMonth, 2026, 10, 1, "DisplayMonth is a month boundary");
            Check(calendar.Days.Length == 42, "Calendar always supplies six weeks");
            Check(calendar.StartDate.DayOfWeek == DayOfWeek.Monday, "Calendar starts on Monday");
            DateTime[] days = calendar.Days;
            for (int i = 1; i < days.Length; i++) Check(days[i] - days[i - 1] == TimeSpan.FromDays(1), "Calendar dates remain consecutive");
            days[0] = DateTime.MinValue;
            Check(calendar.Days[0] == calendar.StartDate, "Callers cannot mutate the calendar through Days");

            calendar.SelectDate(new DateTime(2024, 2, 29));
            DateEquals(calendar.StartDate, 2024, 1, 29, "Leap-month grid starts on the preceding Monday");
            Check(Array.IndexOf(calendar.Days, new DateTime(2024, 2, 29)) >= 0, "Leap day is present");
            calendar.MoveSelection(1);
            DateEquals(calendar.SelectedDate, 2024, 3, 1, "Selection crosses leap day");
            DateEquals(calendar.DisplayMonth, 2024, 3, 1, "Selected date brings its month into view");
            calendar.SelectDate(new DateTime(2000, 2, 28));
            calendar.MoveSelection(1);
            DateEquals(calendar.SelectedDate, 2000, 2, 29, "Year 2000 is a leap year");
            calendar.SelectDate(new DateTime(2100, 2, 28));
            calendar.MoveSelection(1);
            DateEquals(calendar.SelectedDate, 2100, 3, 1, "Year 2100 is not a leap year");

            calendar.SelectDate(new DateTime(2026, 2, 1));
            DateEquals(calendar.StartDate, 2026, 1, 26, "Sunday month-start preserves preceding weekdays");
            calendar.SelectDate(new DateTime(2026, 6, 1));
            DateEquals(calendar.StartDate, 2026, 6, 1, "Monday month-start needs no preceding week");
            calendar.SelectDate(new DateTime(2026, 12, 31));
            calendar.MoveSelection(1);
            DateEquals(calendar.SelectedDate, 2027, 1, 1, "Selection crosses a year boundary");
            calendar.MoveMonth(-1);
            DateEquals(calendar.DisplayMonth, 2026, 12, 1, "Month navigation crosses a year boundary");
            DateEquals(calendar.SelectedDate, 2027, 1, 1, "Browsing months does not overwrite the selection");

            calendar = new WidgetCalendar(new DateTime(2026, 10, 31));
            calendar.SetToday(new DateTime(2026, 11, 1));
            DateEquals(calendar.Today, 2026, 11, 1, "Today advances at midnight");
            DateEquals(calendar.DisplayMonth, 2026, 11, 1, "A calendar showing the current month follows month rollover");
            DateEquals(calendar.SelectedDate, 2026, 11, 1, "Selection following today advances at midnight");
            calendar.SelectDate(new DateTime(2026, 11, 12));
            calendar.SetToday(new DateTime(2026, 11, 2));
            DateEquals(calendar.SelectedDate, 2026, 11, 12, "Today refresh preserves an explicitly selected date");
            calendar.MoveMonth(-2);
            calendar.SetToday(new DateTime(2026, 12, 1));
            DateEquals(calendar.DisplayMonth, 2026, 9, 1, "Today refresh does not interrupt browsing another month");
            DateEquals(calendar.SelectedDate, 2026, 11, 12, "Browsing preserves a selected date during month rollover");
            calendar.GoToToday();
            DateEquals(calendar.DisplayMonth, 2026, 12, 1, "GoToToday returns to the current month");
            DateEquals(calendar.SelectedDate, 2026, 12, 1, "GoToToday selects today");
            calendar.MoveMonth(2);
            calendar.SetToday(new DateTime(2026, 12, 2));
            DateEquals(calendar.DisplayMonth, 2027, 2, 1, "Following selection does not force a browsed month to change");
            DateEquals(calendar.SelectedDate, 2026, 12, 2, "Selection can still follow today while browsing another month");

            calendar = new WidgetCalendar(DateTime.MinValue);
            DateEquals(calendar.Today, 1900, 1, 1, "Constructor clamps the lower date boundary");
            calendar.MoveMonth(int.MinValue);
            DateEquals(calendar.DisplayMonth, 1900, 1, 1, "Huge negative month navigation is safe");
            calendar.MoveSelection(int.MinValue);
            DateEquals(calendar.SelectedDate, 1900, 1, 1, "Huge negative selection navigation is safe");
            calendar.MoveMonth(int.MaxValue);
            DateEquals(calendar.DisplayMonth, 2100, 12, 1, "Huge positive month navigation is safe");
            Check(calendar.Days[41].Year == 2101, "Boundary grid may display next-year adjacent dates");
            calendar.SelectDate(calendar.Days[41]);
            DateEquals(calendar.SelectedDate, 2100, 12, 31, "Adjacent out-of-range cells cannot be selected outside the range");
            calendar.MoveSelection(int.MaxValue);
            DateEquals(calendar.SelectedDate, 2100, 12, 31, "Huge positive selection navigation is safe");
            calendar.SetToday(DateTime.MaxValue);
            DateEquals(calendar.Today, 2100, 12, 31, "SetToday clamps the upper boundary");
            calendar.GoToToday();
            calendar.SetToday(DateTime.MinValue);
            DateEquals(calendar.DisplayMonth, 1900, 1, 1, "Month-following remains safe across the entire supported range");
            DateEquals(calendar.SelectedDate, 1900, 1, 1, "Today-following remains safe across the entire supported range");
            calendar.SelectDate(DateTime.MaxValue);
            DateEquals(calendar.SelectedDate, 2100, 12, 31, "Direct date selection clamps the upper boundary");
            calendar.SelectDate(DateTime.MinValue);
            DateEquals(calendar.SelectedDate, 1900, 1, 1, "Direct date selection clamps the lower boundary");
            Console.WriteLine("PASS: " + assertions + " calendar checks");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }
}
