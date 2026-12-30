using System;

namespace TriTime
{
	public sealed class IntervalResult
	{
		public ZoneDefinition SourceZone { get; private set; }

		public ConversionResult Start { get; private set; }

		public ConversionResult End { get; private set; }

		public bool IsValid
		{
			get
			{
				return End.Utc > Start.Utc;
			}
		}

		public TimeSpan UtcDuration
		{
			get
			{
				return End.Utc - Start.Utc;
			}
		}

		public bool HasAmbiguousEndpoint
		{
			get
			{
				if (!Start.InputAmbiguous)
				{
					return End.InputAmbiguous;
				}
				return true;
			}
		}

		public bool HasInvalidEndpoint
		{
			get
			{
				if (!Start.InputInvalid)
				{
					return End.InputInvalid;
				}
				return true;
			}
		}

		internal IntervalResult(ZoneDefinition sourceZone, ConversionResult start, ConversionResult end)
		{
			SourceZone = sourceZone;
			Start = start;
			End = end;
		}

		public ZoneMoment StartMomentFor(ZoneDefinition zone)
		{
			return Start.MomentFor(zone);
		}

		public ZoneMoment EndMomentFor(ZoneDefinition zone)
		{
			return End.MomentFor(zone);
		}

		public TimeSpan LocalClockSpanFor(ZoneDefinition zone)
		{
			ZoneMoment zoneMoment = StartMomentFor(zone);
			ZoneMoment zoneMoment2 = EndMomentFor(zone);
			if (zoneMoment == null || zoneMoment2 == null)
			{
				return TimeSpan.Zero;
			}
			return zoneMoment2.Wall - zoneMoment.Wall;
		}
	}
}
