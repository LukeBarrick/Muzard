using Application;
using DJHelper.UI;
using Domain;
using Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DJHelper;

internal class Program
{
    static async Task Main(string[] args)
    {
        var host = Host.CreateDefaultBuilder(args)
            .AddDomain()
            .AddApplication()
            .AddInfrastructure()
            .AddPresentation()
            .Build();

        var menu = host.Services.GetRequiredService<MainMenu>();
        await menu.RunAsync();
    }
}
