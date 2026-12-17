using Application.Common.Abstractions;
using DJHelper.UI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

public static class DependencyInjection
{
    public static IHostBuilder AddPresentation(this IHostBuilder host)
    {
        return host.ConfigureServices((_, services) =>
        {
            services.AddSingleton<IProgressReporter, SpectreProgressReporter>();
            services.AddTransient<ManagePlaylistsMenu>();
            services.AddTransient<SyncLibraryMenu>();
            services.AddTransient<SettingsMenu>();
            services.AddTransient<MainMenu>();
        });
    }
}