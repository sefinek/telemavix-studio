namespace Telemavix.Tracks;

/// <summary>
///     Total climb and descent over a series of altitudes. A change counts only once it passes ThresholdMeters from the last counted level: an altitude wanders by a meter or two
///     on its own, and summing every change turns that into climb. The phone app's recorder, FitWriter and Studio's statistics all count with this one, so they agree.
/// </summary>
public sealed class ClimbCounter
{
	public const double ThresholdMeters = 3;

	private double? _level;

	public double AscentMeters { get; private set; }
	public double DescentMeters { get; private set; }

	public void Add(double altitudeMeters)
	{
		if (_level is not { } level)
		{
			_level = altitudeMeters;
			return;
		}

		double change = altitudeMeters - level;
		if (change >= ThresholdMeters) AscentMeters += change;
		else if (change <= -ThresholdMeters) DescentMeters -= change;
		else return;

		_level = altitudeMeters;
	}

	/// <summary>The next altitude starts from its own level: what changed over a break in the series is not counted.</summary>
	public void Restart() => _level = null;
}
