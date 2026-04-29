using Microsoft.Extensions.Hosting;

namespace Domain;

public static class DependencyInjection
{
    public static IHostBuilder AddDomain(this IHostBuilder builder)
    {
        return builder.ConfigureServices((_, _) => { });
    }
}
