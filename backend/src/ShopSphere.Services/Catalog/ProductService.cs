using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Mapping;

namespace ShopSphere.Services.Catalog;

public sealed class ProductService(IUnitOfWork uow, CatalogCache cache) : IProductService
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
        // Admin reads (includeInactive) bypass the cache: they feed the edit form, whose ETag must be the
        // authoritative rowversion for If-Match. Customer reads are cached regardless of visibility and
        // the active check is applied below.
        if (includeInactive)
            return (await uow.Products.GetWithCategoryAsync(id, ct) ?? throw NotFoundException.For("Product", id)).ToDto();

        var product = await cache.GetProductAsync(id, async token =>
            (await uow.Products.GetWithCategoryAsync(id, token) ?? throw NotFoundException.For("Product", id)).ToDto(), ct);

        if (!product.IsActive)
            throw NotFoundException.For("Product", id);
        return product;
    }

    public async Task<ProductDto> CreateAsync(ProductUpsertRequest request, CancellationToken ct = default)
    {
        await EnsureCategoryExists(request.CategoryId, ct);
        var slug = await UniqueSlugAsync(request.Name, null, ct);

        var product = new Product();
        Apply(product, request, slug);
        await uow.Products.AddAsync(product, ct);
        await uow.SaveChangesAsync(ct);
        await cache.InvalidateCategoriesAsync(ct); // product counts per category changed

        return (await uow.Products.GetWithCategoryAsync(product.Id, ct))!.ToDto();
    }

    public async Task<ProductDto> UpdateAsync(int id, ProductUpsertRequest request, byte[] expectedRowVersion, CancellationToken ct = default)
    {
        const string staleMessage = "This product was changed by someone else. Reload it and try again.";

        var product = await uow.Products.GetWithCategoryAsync(id, ct) ?? throw NotFoundException.For("Product", id);

        // Cheap early exit when the client's version is already stale...
        if (!product.RowVersion.AsSpan().SequenceEqual(expectedRowVersion))
            throw new PreconditionFailedException(staleMessage);

        await EnsureCategoryExists(request.CategoryId, ct);

        // ...and the authoritative check: EF adds "WHERE RowVersion = @expected" to the UPDATE, which also
        // catches a write that lands between our read and our save.
        uow.Products.SetOriginalRowVersion(product, expectedRowVersion);

        var slug = product.Name == request.Name ? product.Slug : await UniqueSlugAsync(request.Name, id, ct);
        Apply(product, request, slug);
        product.UpdatedAt = DateTime.UtcNow;

        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            throw new PreconditionFailedException(staleMessage);
        }

        await InvalidateAsync(id, ct);

        return (await uow.Products.GetWithCategoryAsync(id, ct))!.ToDto();
    }

    /// <summary>Soft delete: products referenced by historical orders must remain in the database.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var product = await uow.Products.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Product", id);
        product.IsActive = false;
        product.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        await InvalidateAsync(id, ct);
    }

    private async Task InvalidateAsync(int productId, CancellationToken ct)
    {
        await cache.InvalidateProductsAsync([productId], ct);
        await cache.InvalidateCategoriesAsync(ct); // name/active flag/category may have changed the counts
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
