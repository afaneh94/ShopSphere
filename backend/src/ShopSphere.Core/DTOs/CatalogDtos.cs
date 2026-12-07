using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Core.DTOs;

public sealed record CategoryDto(int Id, string Name, string Slug, string? Description, int ProductCount);

public sealed record CategoryUpsertRequest(
    [Required, MaxLength(100)] string Name,
    [MaxLength(500)] string? Description);

public sealed record ProductDto(
    int Id,
    string Name,
    string Slug,
    string Description,
    decimal Price,
    int Stock,
    string ImageUrl,
    bool IsActive,
    int CategoryId,
    string CategoryName,
    DateTime CreatedAt,
    string RowVersion);

public sealed record ProductUpsertRequest
{
    [Required, MaxLength(150)]
    public string Name { get; init; } = string.Empty;

    [Required, MaxLength(2000)]
    public string Description { get; init; } = string.Empty;

    [Range(0.01, 1_000_000)]
    public decimal Price { get; init; }

    [Range(0, 100_000)]
    public int Stock { get; init; }

    [Required, Url, MaxLength(500)]
    public string ImageUrl { get; init; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int CategoryId { get; init; }

    public bool IsActive { get; init; } = true;

    /// <summary>Base64 rowversion from the last read; enables optimistic concurrency on update.</summary>
    public string? RowVersion { get; init; }
}

public enum ProductSortBy { Newest, Name, Price }

public sealed class ProductQueryParameters
{
    public const int MaxPageSize = 50;
    private int _pageSize = 12;
    private int _page = 1;

    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public ProductSortBy SortBy { get; set; } = ProductSortBy.Newest;
    public bool Descending { get; set; }
    public bool IncludeInactive { get; set; }

    public int Page { get => _page; set => _page = value < 1 ? 1 : value; }
    public int PageSize { get => _pageSize; set => _pageSize = Math.Clamp(value, 1, MaxPageSize); }
}
