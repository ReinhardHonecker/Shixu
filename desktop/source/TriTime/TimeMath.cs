using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace TriTime
{
	public static class TimeMath
	{
		private static readonly string[] WeekdayNames = new string[7] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };

		public static ZoneMoment At(ZoneDefinition zone, DateTimeOffset instant)
		{
			if (zone == null)
			{
				throw new ArgumentNullException("zone");
			}
			TimeSpan offset=zone.OffsetAt(instant);
			bool summer=CivilTimeRules.Covers(instant)?zone.Rules.IsSummer(instant):zone.Zone.IsDaylightSavingTime(instant);
			return new ZoneMoment(zone,instant,offset,summer);
		}

		public static ConversionResult ConvertFromWall(ZoneDefinition source, DateTime wall, bool secondOccurrence)
		{
			if (source == null)
			{
				throw new ArgumentNullException("source");
			}
			DateTime dateTime = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
			var rules=source.Rules;
			TimeSpan[] candidates=rules.ValidOffsets(dateTime);
			bool flag=candidates.Length==0;
			DateTime dateTime2=flag?rules.AfterGap(dateTime):dateTime;
			if(flag)candidates=rules.ValidOffsets(dateTime2);
			if(candidates.Length==0)throw new InvalidOperationException("无法解析此地的当地时间。");
			bool flag2=candidates.Length>1;
			TimeSpan timeSpan=candidates[0],timeSpan2=candidates[candidates.Length-1];
			bool usedSecondOccurrence=secondOccurrence && flag2;
			TimeSpan offset=usedSecondOccurrence?timeSpan2:timeSpan;
			DateTimeOffset dateTimeOffset=new DateTimeOffset(dateTime2.Subtract(offset),TimeSpan.Zero);
			List<ZoneMoment> list = new List<ZoneMoment>();
			ZoneMoment zoneMoment = null;
			for (int i = 0; i < ZoneCatalog.All.Count; i++)
			{
				ZoneDefinition zoneDefinition = ZoneCatalog.All[i];
				ZoneMoment zoneMoment2 = At(zoneDefinition, dateTimeOffset);
				list.Add(zoneMoment2);
				if (zoneDefinition.Key == source.Key)
				{
					zoneMoment = zoneMoment2;
				}
			}
			if (zoneMoment == null)
			{
				zoneMoment = At(source, dateTimeOffset);
			}
			return new ConversionResult(source, dateTime, dateTime2, dateTimeOffset, zoneMoment, new ReadOnlyCollection<ZoneMoment>(list), flag, flag2, usedSecondOccurrence, timeSpan, timeSpan2);
		}

		public static IntervalResult ConvertInterval(ZoneDefinition source, DateTime startWall, DateTime endWall, bool secondOccurrence)
		{
			return ConvertInterval(source, startWall, endWall, secondOccurrence, secondOccurrence);
		}

		public static IntervalResult ConvertInterval(ZoneDefinition source, DateTime startWall, DateTime endWall, bool startLater, bool endLater)
		{
			ConversionResult start = ConvertFromWall(source, startWall, startLater);
			ConversionResult end = ConvertFromWall(source, endWall, endLater);
			return new IntervalResult(source, start, end);
		}

		public static string FormatDuration(TimeSpan duration)
		{
			bool flag = duration < TimeSpan.Zero;
			if (flag)
			{
				duration = duration.Negate();
			}
			long num = (long)duration.TotalMinutes;
			long num2 = num / 1440;
			long num3 = num % 1440 / 60;
			long num4 = num % 60;
			StringBuilder stringBuilder = new StringBuilder();
			if (num2 > 0)
			{
				stringBuilder.Append(num2.ToString(CultureInfo.InvariantCulture));
				stringBuilder.Append(" 天");
			}
			if (num3 > 0)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(num3.ToString(CultureInfo.InvariantCulture));
				stringBuilder.Append(" 小时");
			}
			if (num4 > 0)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(num4.ToString(CultureInfo.InvariantCulture));
				stringBuilder.Append(" 分");
			}
			if (stringBuilder.Length == 0)
			{
				stringBuilder.Append("0 分钟");
			}
			return (flag ? "−" : string.Empty) + stringBuilder.ToString();
		}

		public static DateTime TodayIn(ZoneDefinition zone, DateTimeOffset instant)
		{
			return At(zone, instant).Wall.Date;
		}

		public static string FormatOffset(TimeSpan offset)
		{
			char c = ((offset < TimeSpan.Zero) ? '-' : '+');
			TimeSpan timeSpan = offset.Duration();
			int num = (int)timeSpan.TotalHours;
			return "UTC" + c + num.ToString("00", CultureInfo.InvariantCulture) + ":" + timeSpan.Minutes.ToString("00", CultureInfo.InvariantCulture) + (timeSpan.Seconds==0?"":":"+timeSpan.Seconds.ToString("00",CultureInfo.InvariantCulture));
		}

		public static string WeekdayName(DayOfWeek day)
		{
			return WeekdayNames[(int)day];
		}

		public static string FormatDate(DateTime value)
		{
			return value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		}

		public static string FormatTime(DateTime value)
		{
			return value.ToString("HH:mm", CultureInfo.InvariantCulture);
		}

		public static string FormatTimeWithSeconds(DateTime value)
		{
			return value.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
		}

		public static string FormatUtc(DateTimeOffset utc)
		{
			return utc.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
		}

		public static string FormatDateWithWeekday(DateTime value)
		{
			return FormatDate(value) + " " + WeekdayName(value.DayOfWeek);
		}

		public static string DayDifference(DateTime sourceDate, DateTime targetDate)
		{
			int days = (targetDate.Date - sourceDate.Date).Days;
			if (days == 0)
			{
				return "同日";
			}
			if (days > 0)
			{
				return "晚 " + days.ToString(CultureInfo.InvariantCulture) + " 天";
			}
			return "早 " + (-days).ToString(CultureInfo.InvariantCulture) + " 天";
		}
	}
}
