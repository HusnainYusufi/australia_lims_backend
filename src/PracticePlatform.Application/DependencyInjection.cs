using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using PracticePlatform.Application.Auth;
using PracticePlatform.Application.Tenancy;

namespace PracticePlatform.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<TenantService>();
        services.AddScoped<IValidator<CreateTenantRequest>, CreateTenantRequestValidator>();

        services.AddScoped<AuthService>();
        services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
        services.AddScoped<IValidator<RefreshRequest>, RefreshRequestValidator>();
        services.AddScoped<IValidator<ChangePasswordRequest>, ChangePasswordRequestValidator>();

        return services;
    }
}
