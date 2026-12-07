using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Mapping;

namespace ShopSphere.Services.Catalog;

public sealed class CategoryService(IUnitOfWork uow, CatalogCache cache) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken ct = default) =>
        await cache.GetCategoriesAsync(async token =>
        {
            var rows = await uow.Categories.ListWithProductCountsAsync(token);
            return rows.Select(r => r.Category.ToDto(r.ProductCount)).ToList();
        }, ct);

    public async Task<CategoryDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var category = await uow.Categories.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Category", id);
        return category.ToDto();
    }

    public async Task<CategoryDto> CreateAsync(CategoryUpsertRequest request, CancellationToken ct = default)
    {
        var slug = SlugHelper.Slugify(request.Name);
        if (await uow.Categories.AnyAsync(c => c.Slug == slug, ct))
            throw new ConflictException($"A category named '{request.Name}' already exists.");

        var category = new Category { Name = request.Name.Trim(), Slug = slug, Description = request.Description?.Trim() };
        await uow.Categories.AddAsync(category, ct);
        await uow.SaveChangesAsync(ct);
        await cache.InvalidateCategoriesAsync(ct);
        return category.ToDto();
    }

    public async Task<CategoryDto> UpdateAsync(int id, CategoryUpsertRequest request, CancellationToken ct = default)
    {
        var category = await uow.Categories.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Category", id);
        var slug = SlugHelper.Slugify(request.Name);
        if (await uow.Categories.AnyAsync(c => c.Slug == slug && c.Id != id, ct))
            throw new ConflictException($"A category named '{request.Name}' already exists.");

        category.Name = request.Name.Trim();
        category.Slug = slug;
        category.Description = request.Description?.Trim();
        await uow.SaveChangesAsync(ct);
        await cache.InvalidateCategoriesAsync(ct);
        return category.ToDto();
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var category = await uow.Categories.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Category", id);
        if (await uow.Categories.HasProductsAsync(id, ct))
            throw new ConflictException("Cannot delete a category that still contains products.");

        uow.Categories.Remove(category);
        await uow.SaveChangesAsync(ct);
        await cache.InvalidateCategoriesAsync(ct);
    }
}
