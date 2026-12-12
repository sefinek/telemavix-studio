using System.Globalization;
using System.Xml;
using Telemavix.Core.Localization;
using Telemavix.Tracks;

namespace Telemavix.Core.Telemetry.External;

/// <summary>
///     The track points of a GPX file (trkpt, in every segment of every track): position, elevation and time, and where a point has them the satellite count (sat),
///     Garmin's TrackPointExtension (atemp, hr) and Telemavix GPS's own readings (<see cref="TrackFields.Gpx.Namespace" />). GPX has no
///     timer events; speed is derived from consecutive fixes. Gaps have unknown motion.
///     Points without a time can't be put on the video's clock and are dropped.
///     The XML is read without resolving DTDs or external entities.
/// </summary>
public static class GpxReader
{
	private const string TrackPointExtensionNamespace = "http://www.garmin.com/xmlschemas/TrackPointExtension/v1";

	public static ExternalTrack Read(string path)
	{
		using FileStream stream = File.OpenRead(path);
		return Read(stream);
	}

	public static ExternalTrack Read(Stream stream)
	{
		var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true, IgnoreWhitespace = true };
		using var reader = XmlReader.Create(stream, settings);

		List<ExternalTrackPoint> points = [];
		bool startsSegment = false, hasTrackPoints = false, hasRoute = false;
		TrackCreator? creator = null;
		TrackTimeSource? timeSource = null;
		while (reader.Read())
		{
			if (reader.NodeType != XmlNodeType.Element) continue;
			if (reader.LocalName == "gpx") creator ??= TrackCreator.FromGpx(reader.GetAttribute("creator"));
			if (reader.LocalName == "trkseg") startsSegment = true;
			if (reader.LocalName == TrackFields.Gpx.TimeSource && reader.NamespaceURI == TrackFields.Gpx.Namespace)
			{
				// Reading the content moves past the element's end, onto what the loop's Read would otherwise skip - only indentation or the closing tags here.
				if (Enum.TryParse(reader.ReadElementContentAsString(), out TrackTimeSource source) && Enum.IsDefined(source)) timeSource = source;
				continue;
			}

			if (reader.LocalName is "rte" or "rtept") hasRoute = true;
			if (reader.LocalName != "trkpt") continue;

			hasTrackPoints = true;
			if (ReadPoint(reader) is not { } point) continue;
			points.Add(point with { StartsAfterGap = startsSegment && points.Count > 0 });
			startsSegment = false;
		}

		// A planned route (rte) is where to go, not when the camera was there; its points' times, when it has any, are not a ride's.
		return points.Count < 2 ? throw new InvalidDataException(hasTrackPoints ? CoreStrings.ExternalTrack_GpxNoTimes : hasRoute ? CoreStrings.ExternalTrack_GpxRouteOnly : CoreStrings.ExternalTrack_GpxEmpty) : new ExternalTrack(points, creator: creator, timeSource: timeSource);
	}

	private static ExternalTrackPoint? ReadPoint(XmlReader reader)
	{
		if (!double.TryParse(reader.GetAttribute("lat"), NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) ||
		    !double.TryParse(reader.GetAttribute("lon"), NumberStyles.Float, CultureInfo.InvariantCulture, out double lon))
			return null;

		double? elevation = null, temperature = null;
		DateTime? time = null;
		int? satellites = null, heartRate = null;
		Dictionary<string, string> readings = [];
		PhoneVector? acceleration = null, angularVelocity = null;
		using (XmlReader point = reader.ReadSubtree())
		{
			point.Read();
			point.Read();
			while (!point.EOF)
			{
				if (point.NodeType == XmlNodeType.Element && point.NamespaceURI == TrackFields.Gpx.Namespace)
				{
					switch (point.LocalName)
					{
						case TrackFields.Gpx.Telemetry:
							point.Read();
							break;
						case TrackFields.Gpx.Acceleration:
							acceleration = ReadVector(point);
							point.Skip();
							break;
						case TrackFields.Gpx.AngularVelocity:
							angularVelocity = ReadVector(point);
							point.Skip();
							break;
						default:
							readings[point.LocalName] = point.ReadElementContentAsString();
							break;
					}

					continue;
				}

				if (point.NodeType == XmlNodeType.Element && point.LocalName == "hr" && point.NamespaceURI == TrackPointExtensionNamespace)
				{
					heartRate = int.TryParse(point.ReadElementContentAsString(), NumberStyles.None, CultureInfo.InvariantCulture, out int bpm) && bpm > 0 ? bpm : null;
					continue;
				}

				if (point.NodeType == XmlNodeType.Element && point.LocalName == "atemp" && point.NamespaceURI == TrackPointExtensionNamespace)
				{
					temperature = double.TryParse(point.ReadElementContentAsString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double celsius) && double.IsFinite(celsius) && celsius >= -273.15 ? celsius : null;
					continue;
				}

				if (point.NodeType != XmlNodeType.Element || point.Depth != 1)
				{
					point.Read();
					continue;
				}

				// Both of these move the reader on to the next node, so no Read after them.
				switch (point.LocalName)
				{
					case "ele":
						elevation = double.TryParse(point.ReadElementContentAsString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double ele) ? ele : null;
						break;
					case "time":
						time = DateTimeOffset.TryParse(point.ReadElementContentAsString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset utc)
							? utc.UtcDateTime
							: null;
						break;
					case "sat":
						satellites = int.TryParse(point.ReadElementContentAsString(), NumberStyles.None, CultureInfo.InvariantCulture, out int count) && count <= 250 ? count : null;
						break;
					case "extensions":
						point.Read();
						break;
					default:
						point.Skip();
						break;
				}
			}
		}

		if (time is not { } at) return null;

		var vehicle = new VehicleTelemetry(
			Reading(readings, TrackFields.Gpx.VehicleBattery),
			Reading(readings, TrackFields.Gpx.VehicleVoltage),
			Reading(readings, TrackFields.Gpx.VehicleCurrent),
			Reading(readings, TrackFields.Gpx.VehicleSpeedRaw),
			Reading(readings, TrackFields.Gpx.VehicleTemperature),
			Reading(readings, TrackFields.Gpx.VehicleMode), ReadGroupVoltages(readings),
			Reading(readings, TrackFields.Gpx.VehicleRange),
			Reading(readings, TrackFields.Gpx.VehicleTrip),
			Reading(readings, TrackFields.Gpx.VehicleOdometer));
		var ambient = new AmbientTelemetry(
			Reading(readings, TrackFields.Gpx.AmbientTemperature),
			Reading(readings, TrackFields.Gpx.AmbientHumidity),
			Reading(readings, TrackFields.Gpx.AmbientBattery));
		var phone = new PhoneReading(
			Reading(readings, TrackFields.Gpx.Accuracy) is >= 0 and var accuracy ? accuracy : null,
			Reading(readings, TrackFields.Gpx.Bearing) is >= 0 and <= 360 and var bearing ? bearing : null,
			Reading(readings, TrackFields.Gpx.Pressure) is > 0 and var pressure ? pressure : null,
			Reading(readings, TrackFields.Gpx.BatteryTemperature),
			readings.TryGetValue(TrackFields.Gpx.Charging, out string? charging) && bool.TryParse(charging, out bool isCharging) ? isCharging : null,
			acceleration,
			angularVelocity,
			Reading(readings, TrackFields.Gpx.Light) is >= 0 and var light ? light : null,
			PhoneReading.CellBarsOf(Reading(readings, TrackFields.Gpx.CellLevel)),
			Reading(readings, TrackFields.Gpx.CellDbm) is <= 0 and >= -140 and var dbm ? (int)dbm : null,
			satellites, vehicle == new VehicleTelemetry() ? null : vehicle, ambient == new AmbientTelemetry() ? null : ambient);
		return new ExternalTrackPoint(at, lat, lon, elevation, TemperatureCelsius: temperature, Satellites: satellites, HeartRateBpm: heartRate, Phone: phone.IsEmpty ? null : phone);
	}

	private static double[]? ReadGroupVoltages(Dictionary<string, string> readings)
	{
		if (!readings.TryGetValue(TrackFields.Gpx.GroupVoltages, out string? text) || text.Split(' ') is not { Length: 13 } parts) return null;
		var result = new double[13];
		for (int i = 0; i < result.Length; i++)
			if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out result[i]) || !double.IsFinite(result[i])) return null;
		return result;
	}

	private static double? Reading(Dictionary<string, string> readings, string name)
	{
		return readings.TryGetValue(name, out string? text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) ? value : null;
	}

	private static PhoneVector? ReadVector(XmlReader reader)
	{
		return double.TryParse(reader.GetAttribute("x"), NumberStyles.Float, CultureInfo.InvariantCulture, out double x) &&
		       double.TryParse(reader.GetAttribute("y"), NumberStyles.Float, CultureInfo.InvariantCulture, out double y) &&
		       double.TryParse(reader.GetAttribute("z"), NumberStyles.Float, CultureInfo.InvariantCulture, out double z) &&
		       double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z)
			? new PhoneVector(x, y, z)
			: null;
	}
}
