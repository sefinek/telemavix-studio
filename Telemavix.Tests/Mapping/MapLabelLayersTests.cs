using Telemavix.Core.Mapping;

namespace Telemavix.Tests.Mapping;

[TestClass]
public sealed class MapLabelLayersTests
{
	[TestMethod]
	public void SplitIsTheReverseOfJoin()
	{
		string[] layers = ["https://a/{z}/{y}/{x}", "https://b/{z}/{y}/{x}"];

		CollectionAssert.AreEqual(layers, MapLabelLayers.Split(MapLabelLayers.Join(layers)));
		Assert.IsEmpty(MapLabelLayers.Split(null));
		Assert.IsEmpty(MapLabelLayers.Split(""));
	}
}
