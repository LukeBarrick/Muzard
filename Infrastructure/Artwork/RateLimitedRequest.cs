namespace Infrastructure.Artwork;

internal static class RateLimitedRequest
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// GETs the URL, retrying on HTTP 429 while honouring <c>Retry-After</c>. If the server asks for a
    /// longer wait than <see cref="MaxRetryDelay"/> the 429 response is returned immediately so callers can fail fast.
    /// </summary>
    public static async Task<HttpResponseMessage> GetAsync(
        HttpClient client, string url, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var response = await client.GetAsync(url, cancellationToken);
            if ((int)response.StatusCode != 429 || attempt == MaxAttempts)
                return response;

            var delay = response.Headers.RetryAfter?.Delta ?? DefaultRetryDelay;
            if (delay > MaxRetryDelay)
                return response;

            response.Dispose();
            await Task.Delay(delay, cancellationToken);
        }
    }

    public static TimeSpan? GetRetryAfter(HttpResponseMessage response) => response.Headers.RetryAfter?.Delta;
}
