namespace Telemavix.Core.Telemetry.External;

public enum TrackAlignmentMethod
{
	/// <summary>The track holds the camera's own start and stop of recording, which is as long as the footage: the start is known to the frame.</summary>
	RecordingSpan,

	/// <summary>The container's creation time falls inside one of the track's recording spans, or (a track with none) the recording overlaps the track; it is off by the difference of the two clocks.</summary>
	ContainerClock,

	/// <summary>The recording's own GPS time, confirmed by its positions lying where the track's are at that time.</summary>
	GpsClock,

	/// <summary>Matched by how the camera and the track moved - an approximation (see TrackSyncEstimate).</summary>
	Motion
}

/// <summary>Where the recording's first frame lies on a track, and how that was found.</summary>
public sealed record TrackAlignment(DateTime VideoStartUtc, TrackAlignmentMethod Method, double? Correlation = null)
{
	/// <summary>Whether the user should check the result on the picture: only a recording span is exact.</summary>
	public bool NeedsVerification => Method != TrackAlignmentMethod.RecordingSpan;

	/// <summary>
	///     How many seconds later (negative: earlier) the recording's first frame lies on the track under `synchronization` than under this proposal.
	///     For a proposal that comes from the camera's clock it is how far that clock is behind (negative: ahead of) the track's.
	/// </summary>
	public double ShiftOf(TrackSynchronization synchronization) => (synchronization.At(0) - VideoStartUtc).TotalSeconds;
}
