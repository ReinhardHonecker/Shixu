using System;

namespace TriTime
{
	public sealed class ZoneMoment
	{
		public ZoneDefinition Zone { get; private set; }

		public DateTimeOffset Local { get; private set; }

		public TimeSpan Offset { get; private set; }
		public DateTime Wall { get; private set; }

		public bool IsDaylight { get; private set; }

		public string Abbreviation { get; private set; }

		public string DaylightLabel { get; private set; }

		internal ZoneMoment(ZoneDefinition zone, DateTimeOffset instant, TimeSpan offset, bool isDaylight)
		{
			Zone = zone;
			Offset=offset;
			// DateTimeOffset itself only allows whole minutes. Wall retains historical seconds.
			Local=instant.ToOffset(TimeSpan.FromMinutes((int)offset.TotalMinutes));
			Wall=DateTime.SpecifyKind(instant.UtcDateTime.Add(offset),DateTimeKind.Unspecified);
			IsDaylight = isDaylight;
			Abbreviation = zone.Abbreviation(isDaylight);
			DaylightLabel = isDaylight ? "夏令时" : "标准时";
		}
	}
}
