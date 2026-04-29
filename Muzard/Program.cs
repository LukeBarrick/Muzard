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

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var menu = host.Services.GetRequiredService<MainMenu>();
        await menu.RunAsync(cts.Token);
    }
}
