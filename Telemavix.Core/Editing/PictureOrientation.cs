using System.Text.Json.Serialization;
using Telemavix.Core.Ffmpeg;

namespace Telemavix.Core;

/// <summary>
///     How the recording's picture is shown and rendered. A half turn also turns gravity's sideways and vertical axes
///     (TelemetryProcessor), as the picture's right is then the camera body's left. 360 recordings level themselves instead.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PictureOrientation>))]
public enum PictureOrientation
{
	/// <summary>As the file's display matrix says.</summary>
	Auto,
	/// <summary>The stored picture, whatever the file says.</summary>
	AsStored,
	/// <summary>The stored picture turned by half a turn.</summary>
	UpsideDown
}

public static class PictureOrientationExtensions
{
	/// <summary>Whether the picture ends up turned by half a turn from the way it is stored.</summary>
	public static bool Turns(this PictureOrientation orientation, VideoInfo video)
	{
		return orientation == PictureOrientation.UpsideDown || (orientation == PictureOrientation.Auto && video.UpsideDown);
	}
}
