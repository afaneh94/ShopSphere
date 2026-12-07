using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Mapping;

namespace ShopSphere.Services.Catalog;

public sealed class ProductService(IUnitOfWork uow) : IProductService
{
    public async Task<PagedResult<ProductDto>> SearchAsync(ProductQueryParameters query, CancellationToken ct = default)
    {
        if (query is { MinPrice: { } min, MaxPrice: { } max } && min > max)
            throw new BusinessRuleException("MinPrice cannot be greater than MaxPrice.");

        var page = await uow.Products.SearchAsync(query, ct);
        return new PagedResult<ProductDto>(page.Items.Select(p => p.ToDto()).ToList(), page.TotalCount, page.Page, page.PageSize);
    }

    public async Task<ProductDto> GetByIdAsync(int id, bool includeInactive, CancellationToken ct = default)
    {
        var product = await uow.Products.GetWithCategoryAsync(id, ct);
        if (product is null || (!product.IsActive && !includeInactive))
            throw NotFoundException.For("Product", id);
        return product.ToDto();
    }

    public async Task<ProductDto> CreateAsync(ProductUpsertRequest request, CancellationToken ct = default)
    {
        await EnsureCategoryExists(request.CategoryId, ct);
        var slug = await UniqueSlugAsync(request.Name, null, ct);

        var product = new Product();
        Apply(product, request, slug);
        await uow.Products.AddAsync(product, ct);
        await uow.SaveChangesAsync(ct);

        return (await uow.Products.GetWithCategoryAsync(product.Id, ct))!.ToDto();
    }

    public async Task<ProductDto> UpdateAsync(int id, ProductUpsertRequest request, CancellationToken ct = default)
    {
        var product = await uow.Products.GetWithCategoryAsync(id, ct) ?? throw NotFoundException.For("Product", id);
        await EnsureCategoryExists(request.CategoryId, ct);

        // Optimistic concurrency: if the client sent the rowversion it last saw, EF will compare it on save.
        if (!string.IsNullOrWhiteSpace(request.RowVersion))
            uow.Products.SetOriginalRowVersion(product, Convert.FromBase64String(request.RowVersion));

        var slug = product.Name == request.Name ? product.Slug : await UniqueSlugAsync(request.Name, id, ct);
        Apply(product, request, slug);
        product.UpdatedAt = DateTime.UtcNow;

        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            throw new ConflictException("This product was changed by someone else. Reload it and try again.");
        }

        return (await uow.Products.GetWithCategoryAsync(id, ct))!.ToDto();
    }

    /// <summary>Soft delete: products referenced by historical orders must remain in the database.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var product = await uow.Products.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Product", id);
        product.IsActive = false;
        product.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
    }

    private static void Apply(Product product, ProductUpsertRequest request, string slug)
    {
        product.Name = request.Name.Trim();
        product.Slug = slug;
        product.Description = request.Description.Trim();
        product.Price = decimal.Round(request.Price, 2);
        product.Stock = request.Stock;
        product.ImageUrl = request.ImageUrl.Trim();
        product.CategoryId = request.CategoryId;
        product.IsActive = request.IsActive;
    }

    private async Task EnsureCategoryExists(int categoryId, CancellationToken ct)
    {
        if (!await uow.Categories.AnyAsync(c => c.Id == categoryId, ct))
            throw new BusinessRuleException($"Category '{categoryId}' does not exist.");
    }

    private async Task<string> UniqueSlugAsync(string name, int? excludeId, CancellationToken ct)
    {
        var baseSlug = SlugHelper.Slugify(name);
        var slug = baseSlug;
        for (var i = 2; await uow.Products.AnyAsync(p => p.Slug == slug && p.Id != excludeId, ct); i++)
            slug = $"{baseSlug}-{i}";
        return slug;
    }
}
