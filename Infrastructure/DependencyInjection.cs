using Application.Common.Abstractions;
using Domain.Repositories;
using Domain.Services;
using Infrastructure.Config;
using Infrastructure.Options;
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

            // HttpClient factory for all outbound HTTP calls (Spotify auth + API)
            services.AddHttpClient();

            // Handles PKCE auth flow and token caching; singleton so token is reused
            services.AddSingleton<SpotifyAuthService>();
            services.AddSingleton<IPlaylistRepository, SpotifyPlaylistRepository>();
            services.AddScoped<ITrackDownloadService, YtDlpTrackDownloadService>();
            services.AddSingleton<IPlaylistConfigRepository, FilePlaylistConfigRepository>();
        });
    }
}
