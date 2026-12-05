using System.Text.Json;
using Telemavix.Core.Localization;
using Telemavix.Core.Logging;

namespace Telemavix.Core.Mapping;

/// <summary>
///     A credit list asked of a server once per run and kept in memory: callers at the same time share one request, and after a
///     failure the server is left alone for a minute.
/// </summary>
internal sealed class FetchedOnce<T> where T : class
{
	private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(1);

	private readonly SemaphoreSlim _gate = new(1, 1);
	private T? _value;
	private DateTime _failedAt;

	/// <summary>The value, or null when it can't be had now.</summary>
	public async Task<T?> GetAsync(Func<CancellationToken, Task<T>> fetch, CancellationToken ct)
	{
		if (_value is { } ready) return ready;

		await _gate.WaitAsync(ct);
		try
		{
			if (_value is null && DateTime.UtcNow - _failedAt >= RetryAfterFailure)
			{
				try
				{
					_value = await fetch(ct);
				}
				catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException
					                           or InvalidOperationException && !ct.IsCancellationRequested)
				{
					_failedAt = DateTime.UtcNow;
					AppLogger.Warn(ex, CoreStrings.Map_AttributionFailed);
				}
			}

			return _value;
		}
		finally
		{
			_gate.Release();
		}
	}
}
