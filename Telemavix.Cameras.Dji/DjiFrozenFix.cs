using Telemavix.Core.Telemetry;

namespace Telemavix.Cameras.Dji;

/// <summary>
///     A camera fed its GPS by a remote (a phone with Telemavix GPS) goes on writing the last position and time it got when the feed stops, still marked as a valid fix
///     (observed on an Osmo Action 6: 6 min 26 s of it). The receiver's clock tells that apart from standing still: it ticks every second wherever the camera is
///     (a whole second of it was repeated for 1.72 s at most on over 100 minutes of footage), so a position and a clock both unchanged for longer are no reading.
/// </summary>
internal static class DjiFrozenFix
{
	/// <summary>A stretch this long with the same position and time is a stopped feed.</summary>
	private const double FrozenSeconds = 3;

	/// <summary>The start of a frozen stretch is still the real reading: the time it carries lasts this long anyway.</summary>
	private const double FreshSeconds = 1;

	/// <summary>
	///     Marks the frames of every stopped feed as without a fix: the position is held, as for any loss, and the speed and time that only repeat the last reading are dropped.
	///     Returns the stretches marked, in the recording's seconds.
	/// </summary>
	public static List<(double Start, double End)> Mark(List<TelemetryFrame> frames)
	{
		List<(double Start, double End)> marked = [];
		int start = 0;
		for (int i = 1; i <= frames.Count && frames.Count > 0; i++)
		{
			if (i < frames.Count && Repeats(frames[start], frames[i])) continue;

			double from = frames[start].SampleTimeSeconds;
			if (frames[i - 1].SampleTimeSeconds - from >= FrozenSeconds)
			{
				int first = start;
				while (frames[first].SampleTimeSeconds - from < FreshSeconds) first++;
				marked.Add((frames[first].SampleTimeSeconds, frames[i - 1].SampleTimeSeconds));
				for (int j = first; j < i; j++) frames[j] = frames[j] with { HasGpsFix = false, GpsSpeedMs = null, GpsTimestamp = null, TelemetryFrozen = true };
			}

			start = i;
		}

		return marked;
	}

	private static bool Repeats(TelemetryFrame first, TelemetryFrame frame)
	{
		return first is { HasGpsFix: true, GpsTimestamp: not null } && frame.HasGpsFix && frame.GpsTimestamp == first.GpsTimestamp
		       && frame.Latitude == first.Latitude && frame.Longitude == first.Longitude;
	}
}
