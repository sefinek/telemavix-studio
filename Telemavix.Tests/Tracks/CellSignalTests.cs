using System.Text;
using Telemavix.Core.Telemetry.External;
using Telemavix.Tracks;

namespace Telemavix.Tests.Tracks;

[TestClass]
public sealed class CellSignalTests
{
	private static Track Sample(int level = 3) => new([
		.. Enumerable.Range(0, 20).Select(i => new TrackPoint(
			new DateTime(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc).AddSeconds(i), 52.0 + i * 1e-4, 21.0, 100, 5, DistanceMeters: i * 5.0,
			Phone: new PhoneTelemetry(CellSignalLevel: level, CellSignalDbm: -95)))
	]);

	[TestMethod]
	public void GpxCarriesTheMobileSignal()
	{
		using var stream = new MemoryStream();
		GpxWriter.Write(Sample(), stream);

		string xml = Encoding.UTF8.GetString(stream.ToArray());
		StringAssert.Contains(xml, "<tmx:cellLevel>3</tmx:cellLevel>");
		StringAssert.Contains(xml, "<tmx:cellDbm>-95</tmx:cellDbm>");
		Assert.AreEqual(20, GpxReader.Read(new MemoryStream(stream.ToArray())).Points.Count);
	}

	[TestMethod]
	[DataRow(5, 4)]
	[DataRow(6, null)]
	public void ALevelAboveFourBarsIsFullBarsUpToFive(int written, int? read)
	{
		using var fit = new MemoryStream();
		FitWriter.Write(Sample(written), fit);
		using var gpx = new MemoryStream();
		GpxWriter.Write(Sample(written), gpx);

		Assert.AreEqual(read, FitReader.Read(fit.ToArray()).Points[0].Phone!.CellSignalLevel);
		Assert.AreEqual(read, GpxReader.Read(new MemoryStream(gpx.ToArray())).Points[0].Phone!.CellSignalLevel);
	}

	[TestMethod]
	[DataRow(TrackTimeSource.Satellites)]
	[DataRow(TrackTimeSource.Phone)]
	public void TheMillisecondsAndTheTimeSourceSurviveBothFormats(TrackTimeSource source)
	{
		DateTime start = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);
		int[] milliseconds = [123, 1499, 2500, 3999, 8001];
		var track = new Track([.. milliseconds.Select(ms => new TrackPoint(start.AddMilliseconds(ms), 52.0 + ms * 1e-7, 21.0, 100, 5))],
			[new TrackPause(start.AddMilliseconds(4250), start.AddMilliseconds(7750))], timeSource: source);
		using var fit = new MemoryStream();
		FitWriter.Write(track, fit);
		using var gpx = new MemoryStream();
		GpxWriter.Write(track, gpx);

		ExternalTrack fromFit = FitReader.Read(fit.ToArray());
		ExternalTrack fromGpx = GpxReader.Read(new MemoryStream(gpx.ToArray()));

		CollectionAssert.AreEqual(track.Points.Select(p => p.Utc).ToArray(), fromFit.Points.Select(p => p.Utc).ToArray());
		CollectionAssert.AreEqual(track.Points.Select(p => p.Utc).ToArray(), fromGpx.Points.Select(p => p.Utc).ToArray());
		Assert.AreEqual(new ExternalTrackPause(start.AddMilliseconds(4250), start.AddMilliseconds(7750)), fromFit.Pauses.Single());
		Assert.AreEqual(source, fromFit.TimeSource);
		Assert.AreEqual(source, fromGpx.TimeSource);
	}

	[TestMethod]
	public void FitCarriesTheMobileSignalAndStillReadsInStudio()
	{
		using var stream = new MemoryStream();
		FitWriter.Write(Sample(), stream);

		StringAssert.Contains(Encoding.ASCII.GetString(stream.ToArray()), "cell_dbm");
		Assert.AreEqual(20, FitReader.Read(stream.ToArray()).Points.Count);
	}
}
