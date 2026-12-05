using Telemavix.Core.Mapping;

namespace Telemavix.Tests.Mapping;

[TestClass]
public sealed class ThunderforestPlanTests
{
	private static readonly Dictionary<string, string> Keys = new() { [MapProviders.ThunderforestKeyGroup] = "t" };

	[TestMethod]
	public void NothingIsFetched_UntilThePlanIsConfirmed()
	{
		var unconfirmed = new MapSources(Keys);
		var confirmed = new MapSources(Keys, BulkPlanConfirmed: true);

		Assert.IsNotNull(unconfirmed.SetupProblem("thunderforest-cycle"));
		Assert.AreEqual("", unconfirmed.UrlTemplate("thunderforest-cycle"));
		Assert.IsNull(confirmed.SetupProblem("thunderforest-cycle"));
		Assert.Contains("apikey=t", confirmed.UrlTemplate("thunderforest-cycle"));
	}

	[TestMethod]
	public void ACustomAddressOnThunderforest_NeedsTheConfirmationToo()
	{
		const string url = "https://tile.thunderforest.com/cycle/{z}/{x}/{y}.png";

		Assert.IsNotNull(new MapSources(CustomUrlTemplate: url).SetupProblem(MapProviders.CustomId));
		Assert.IsNull(new MapSources(CustomUrlTemplate: url, BulkPlanConfirmed: true).SetupProblem(MapProviders.CustomId));
	}
}
