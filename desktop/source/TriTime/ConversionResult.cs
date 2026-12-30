using System;
using System.Collections.Generic;

namespace TriTime
{
	public sealed class ConversionResult
	{
		public ZoneDefinition SourceZone { get; private set; }

		public DateTime RequestedWall { get; private set; }

		public DateTime EffectiveSourceWall { get; private set; }

		public DateTimeOffset Utc { get; private set; }

		public ZoneMoment Source { get; private set; }

		public IList<ZoneMoment> Moments { get; private set; }

		public bool InputInvalid { get; private set; }

		public bool InputAmbiguous { get; private set; }

		public bool UsedSecondOccurrence { get; private set; }

		public TimeSpan FirstOccurrenceOffset { get; private set; }

		public TimeSpan SecondOccurrenceOffset { get; private set; }

		internal ConversionResult(ZoneDefinition sourceZone, DateTime requestedWall, DateTime effectiveSourceWall, DateTimeOffset utc, ZoneMoment source, IList<ZoneMoment> moments, bool inputInvalid, bool inputAmbiguous, bool usedSecondOccurrence, TimeSpan firstOccurrenceOffset, TimeSpan secondOccurrenceOffset)
		{
			SourceZone = sourceZone;
			RequestedWall = requestedWall;
			EffectiveSourceWall = effectiveSourceWall;
			Utc = utc;
			Source = source;
			Moments = moments;
			InputInvalid = inputInvalid;
			InputAmbiguous = inputAmbiguous;
			UsedSecondOccurrence = usedSecondOccurrence;
			FirstOccurrenceOffset = firstOccurrenceOffset;
			SecondOccurrenceOffset = secondOccurrenceOffset;
		}

		public ZoneMoment MomentFor(ZoneDefinition zone)
		{
			for (int i = 0; i < Moments.Count; i++)
			{
				if (zone != null && Moments[i].Zone.Key == zone.Key)
				{
					return Moments[i];
				}
			}
			return null;
		}
	}
}
