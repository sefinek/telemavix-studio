using Telemavix.Core.Mapping;

namespace Telemavix.Tests.Mapping;

[TestClass]
public sealed class FetchedOnceTests
{
	[TestMethod]
	public async Task CallersAtTheSameTime_ShareOneRequest()
	{
		var once = new FetchedOnce<string>();
		var answer = new TaskCompletionSource<string>();
		int requests = 0;

		Task<string?> Ask()
		{
			return once.GetAsync(_ =>
			{
				requests++;
				return answer.Task;
			}, CancellationToken.None);
		}

		Task<string?> first = Ask(), second = Ask();
		answer.SetResult("a");

		Assert.AreEqual("a", await first);
		Assert.AreEqual("a", await second);
		Assert.AreEqual("a", await Ask());
		Assert.AreEqual(1, requests);
	}

	[TestMethod]
	public async Task AFailedRequest_IsNotRepeatedAtOnce()
	{
		var once = new FetchedOnce<string>();
		int requests = 0;

		Task<string?> Ask()
		{
			return once.GetAsync(_ =>
			{
				requests++;
				return Task.FromException<string>(new HttpRequestException());
			}, CancellationToken.None);
		}

		Assert.IsNull(await Ask());
		Assert.IsNull(await Ask());
		Assert.AreEqual(1, requests);
	}

	[TestMethod]
	public async Task ACancelledRequest_DoesNotCountAsAFailure()
	{
		var once = new FetchedOnce<string>();
		using var cancel = new CancellationTokenSource();

		await Assert.ThrowsAsync<OperationCanceledException>(() => once.GetAsync(async token =>
		{
			await cancel.CancelAsync();
			token.ThrowIfCancellationRequested();
			return "never";
		}, cancel.Token));

		Assert.AreEqual("a", await once.GetAsync(_ => Task.FromResult("a"), CancellationToken.None));
	}
}
