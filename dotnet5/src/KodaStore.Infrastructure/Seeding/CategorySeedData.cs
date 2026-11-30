using KodaStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace KodaStore.Infrastructure.Seeding;

public static class CategorySeedData
{
    private const int MaxCategoryNameLength = 30;

    private static string NormalizeCategoryName(string? rawName)
    {
        var trimmed = string.IsNullOrWhiteSpace(rawName) ? "Uncategorized" : rawName.Trim();
        var normalized = trimmed.Length > MaxCategoryNameLength
            ? trimmed[..MaxCategoryNameLength].Trim()
            : trimmed;

        return string.IsNullOrWhiteSpace(normalized) ? "Uncategorized" : normalized;
    }

    public static void Seed(DbContext context)
    {
        var products = context.Set<Product>().ToList();
        var categories = context.Set<Category>().ToList();
        var names = products
            .Select(p => NormalizeCategoryName(p.Category))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var name in names)
        {
            if (categories.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
                continue;

            var category = new Category(name);
            context.Set<Category>().Add(category);
            categories.Add(category);
        }
        context.SaveChanges();

        foreach (var product in products)
        {
            var normalizedName = NormalizeCategoryName(product.Category);
            var category = categories.FirstOrDefault(c =>
                string.Equals(c.Name.Trim(), normalizedName, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(
                    $"Category not found for product '{product.ProductCode}' with raw category '{product.Category}' (normalized: '{normalizedName}').");

            if (product.CategoryId != category.Id)
                product.AssignCategory(category);
        }
        context.SaveChanges();
    }

    public static async Task SeedAsync(DbContext context, CancellationToken ct)
    {
        var products = await context.Set<Product>().ToListAsync(ct);
        var categories = await context.Set<Category>().ToListAsync(ct);
        var names = products
            .Select(p => NormalizeCategoryName(p.Category))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var name in names)
        {
            if (categories.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
                continue;

            var category = new Category(name);
            await context.Set<Category>().AddAsync(category, ct);
            categories.Add(category);
        }
        await context.SaveChangesAsync(ct);

        foreach (var product in products)
        {
            var normalizedName = NormalizeCategoryName(product.Category);
            var category = categories.FirstOrDefault(c =>
                string.Equals(c.Name.Trim(), normalizedName, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(
                    $"Category not found for product '{product.ProductCode}' with raw category '{product.Category}' (normalized: '{normalizedName}').");

            if (product.CategoryId != category.Id)
                product.AssignCategory(category);
        }
        await context.SaveChangesAsync(ct);
    }
}