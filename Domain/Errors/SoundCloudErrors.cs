using Domain.Common.Abstractions;

namespace Domain.Abstractions;

public static class SoundCloudErrors
{
    public static readonly Error InvalidUrl = new("SoundCloud.InvalidUrl", "The provided SoundCloud playlist URL or URN is not valid.");
    public static readonly Error NotFound = new("SoundCloud.NotFound", "The playlist could not be found. It may be private or deleted.");
    public static readonly Error Unauthorized = new("SoundCloud.Unauthorized", "Unable to authenticate with the SoundCloud API. Check your client credentials.");
    public static readonly Error ApiError = new("SoundCloud.ApiError", "An error occurred while communicating with the SoundCloud API.");
}
