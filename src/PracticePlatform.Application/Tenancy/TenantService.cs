using FluentValidation;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Application.Common;
using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Application.Tenancy;

/// <summary>
/// Tenant provisioning and administration. This service is the exemplar slice
/// for the platform: validate → apply domain behaviour → persist through the
/// unit of work (which writes the audit trail as part of the same transaction).
/// </summary>
public sealed class TenantService(
    ITenantRepository repository,
    IValidator<CreateTenantRequest> validator,
    IUnitOfWork unitOfWork)
{
    public async Task<TenantDto> CreateAsync(CreateTenantRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var tenant = Tenant.Create(request.Code, request.Name);

        if (await repository.CodeExistsAsync(tenant.Code, cancellationToken))
        {
            throw new ConflictException($"A tenant with code '{tenant.Code}' already exists.");
        }

        repository.Add(tenant);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return TenantDto.From(tenant);
    }

    public async Task<TenantDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenant = await repository.GetAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{id}' was not found.");
        return TenantDto.From(tenant);
    }

    public async Task<IReadOnlyList<TenantDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var tenants = await repository.ListAsync(cancellationToken);
        return [.. tenants.Select(TenantDto.From)];
    }
}
