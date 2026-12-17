using Application.Common.Abstractions;
using Domain.Services;
using Infrastructure.Artwork;
using Infrastructure.Common;
using Infrastructure.Config;
using Infrastructure.Options;
using Infrastructure.SoundCloud;
using Infrastructure.Spotify;
using Infrastructure.YtDlp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Infrastructure;

public static class DependencyInjection
{
    public static IHostBuilder AddInfrastructure(this IHostBuilder builder)
    {
        return builder.ConfigureServices((context, services) =>
        {
            services.Configure<SpotifyOptions>(
                context.Configuration.GetSection(SpotifyOptions.SectionName));

            services.Configure<YtDlpOptions>(
                context.Configuration.GetSection(YtDlpOptions.SectionName));

            services.Configure<SoundCloudOptions>(
                context.Configuration.GetSection(SoundCloudOptions.SectionName));

            // HttpClient factory for all outbound HTTP calls
            services.AddHttpClient();

            // Spotify — auth singleton so token is reused across requests
            services.AddSingleton<SpotifyAuthService>();

            // SoundCloud — auth singleton so token is reused across requests
            services.AddSingleton<SoundCloudAuthService>();

            // Platform strategies — registered as IPlaylistFetchStrategy so the
            // resolver receives all of them via IEnumerable<IPlaylistFetchStrategy>
            services.AddSingleton<IPlaylistFetchStrategy, SpotifyPlaylistFetchStrategy>();
            services.AddSingleton<IPlaylistFetchStrategy, SoundCloudPlaylistFetchStrategy>();

            // Resolver selects the correct strategy at runtime with no type-checking
            services.AddSingleton<IPlaylistStrategyResolver, PlaylistStrategyResolver>();

            services.AddSingleton<ITrackDownloadService, YtDlpTrackDownloadService>();
            services.AddSingleton<ITrackDownloadService, SoundCloudYtDlpTrackDownloadService>();
            services.AddSingleton<ITrackDownloadServiceResolver, TrackDownloadServiceResolver>();
            services.AddSingleton<IPlaylistConfigRepository, FilePlaylistConfigRepository>();
                        services.AddSingleton<ISettingsRepository, FileSettingsRepository>();

            services.AddSingleton<IArtworkProvider, SpotifyArtworkProvider>();
            services.AddSingleton<IArtworkProvider, SoundCloudArtworkProvider>();
            services.AddSingleton<IArtworkProviderResolver, ArtworkProviderResolver>();
            services.AddSingleton<ITrackArtworkTagService, TagLibTrackArtworkTagService>();
        });
    }
}
