using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using LCP.Mobile.Components.Services;

namespace LCP.Mobile.Components.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddLcpMobileComponents(this IServiceCollection services, string? apiBaseUrl = null)
    {
        services.AddAuthorizationCore();
        services.AddScoped<ITokenStorage>(sp => new InMemoryTokenStorage(apiBaseUrl ?? "https://logisticacentropais.runasp.net"));
        services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();
        services.AddScoped<CustomAuthStateProvider>(sp => (CustomAuthStateProvider)sp.GetRequiredService<AuthenticationStateProvider>());
        services.AddScoped<IMobileApiClient, MobileApiClient>();
        services.AddScoped<UiNotificationService>();

        return services;
    }
}

