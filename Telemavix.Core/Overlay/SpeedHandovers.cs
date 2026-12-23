using Telemavix.Core.Telemetry;

namespace Telemavix.Core.Overlay;

/// <summary>
///     Where a speed gauge passes from the GPS to the scooter's speed standing in for it, and back. The two never quite agree, so the difference
///     at the handover is faded out instead of making the needle jump. Found once in the whole set of frames, so a frame draws the same whatever was drawn before it.
/// </summary>
internal sealed class SpeedHandovers
{
	internal const double FadeSeconds = 0.5;

	private readonly List<(double Time, double Offset)> _handovers = [];

	public static SpeedHandovers Find(IReadOnlyList<DerivedFrame> frames, Func<DerivedFrame, double?> gps, Func<DerivedFrame, double?> scooter)
	{
		var found = new SpeedHandovers();
		for (int i = 1; i < frames.Count; i++)
		{
			DerivedFrame before = frames[i - 1], after = frames[i];
			double? gpsBefore = gps(before), gpsAfter = gps(after);
			// The first fix after a loss is marked like a cut for the route, but the picture runs on through it.
			bool cut = after is { StartsAfterCut: true, Raw.GapWithinRecording: false };
			if (gpsBefore is null == gpsAfter is null && !cut) continue;

			double from = before.Raw.SampleTimeSeconds, to = after.Raw.SampleTimeSeconds;
			bool runsOn = !cut && to - from <= FrameInterpolation.MaxSpanSeconds;

			// FrameInterpolation takes the fix of the nearest frame, so between two frames the source changes halfway.
			double time = runsOn ? (from + to) / 2 : to;
			double offset = runsOn && (gpsBefore ?? scooter(before)) is { } last && (gpsAfter ?? scooter(after)) is { } first ? last + found.OffsetAt(time) - first : 0;
			found._handovers.Add((time, offset));
		}

		return found;
	}

	/// <summary>What to add to the speed shown at `seconds`, so it runs on from the other source's.</summary>
	public double OffsetAt(double seconds)
	{
		int index = _handovers.FindLastIndex(h => h.Time <= seconds);
		if (index < 0) return 0;

		double progress = Math.Min((seconds - _handovers[index].Time) / FadeSeconds, 1);
		return _handovers[index].Offset * (1 - progress * progress * (3 - 2 * progress));
	}
}
