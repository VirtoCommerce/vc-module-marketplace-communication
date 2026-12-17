using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VirtoCommerce.MarketplaceCommunicationModule.Core;
using VirtoCommerce.MarketplaceCommunicationModule.Core.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Data;
using VirtoCommerce.MarketplaceCommunicationModule.Data.Repositories;
using VirtoCommerce.MarketplaceCommunicationModule.Data.Services;
using VirtoCommerce.MarketplaceCommunicationModule.Web.Authorization;
using VirtoCommerce.MarketplaceCommunicationModule.Web.Filters;
using VirtoCommerce.Platform.Core.Modularity;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.MarketplaceCommunicationModule.Web;

public class Module : IModule, IHasConfiguration
{
    public ManifestModuleInfo ModuleInfo { get; set; }
    public IConfiguration Configuration { get; set; }

    public void Initialize(IServiceCollection serviceCollection)
    {
        // Initialize database
        var connectionString = Configuration.GetConnectionString(ModuleInfo.Id) ??
                               Configuration.GetConnectionString("VirtoCommerce");

        serviceCollection.AddDbContext<MarketplaceCommunicationModuleDbContext>(options => options.UseSqlServer(connectionString));

        serviceCollection.AddMediatR(configuration => configuration.RegisterServicesFromAssemblyContaining<Anchor>());

        serviceCollection.AddSingleton<IUserIdProvider, PushNotificationOperatorIdProvider>();

        serviceCollection.AddTransient<ISellerMessageAccessService, SellerMessageAccessService>();

        serviceCollection.AddTransient<CommunicationApiExceptionFilter>();
        serviceCollection.Configure<MvcOptions>(options => options.Filters.AddService<CommunicationApiExceptionFilter>());
    }

    public void PostInitialize(IApplicationBuilder appBuilder)
    {
        var serviceProvider = appBuilder.ApplicationServices;

        // Register settings
        var settingsRegistrar = serviceProvider.GetRequiredService<ISettingsRegistrar>();
        settingsRegistrar.RegisterSettings(ModuleConstants.Settings.AllSettings, ModuleInfo.Id);

        //Register module authorization
        appBuilder.UseModuleAuthorization();

        // Apply migrations
        //using var serviceScope = serviceProvider.CreateScope();
        //using var dbContext = serviceScope.ServiceProvider.GetRequiredService<MarketplaceCommunicationModuleDbContext>();
        //dbContext.Database.Migrate();

    }

    public void Uninstall()
    {
        // Nothing to do here
    }
}
