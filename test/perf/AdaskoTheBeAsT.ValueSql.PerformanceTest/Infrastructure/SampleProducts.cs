using System;
using System.Collections.Generic;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Entities;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;

internal static class SampleProducts
{
    private static readonly string[] Categories =
    [
        "Electronics", "Clothing", "Food", "Books", "Sports",
        "Home", "Garden", "Toys", "Health", "Beauty",
    ];

    public static List<Product> Create(int count)
    {
        var now = DateTime.UtcNow;
        var guid = Guid.NewGuid();
        var products = new List<Product>(count);
        for (var i = 0; i < count; i++)
        {
            products.Add(new Product
            {
                Id = i + 1,
                Name = $"Product {i}",
                Description = i % 3 == 0 ? null : $"Desc {i}",
                Price = 19.99m + (i % 100),
                Quantity = i % 50,
                Category = Categories[i % Categories.Length],
                IsActive = (i & 1) == 0,
                CreatedAt = now,
                ModifiedAt = (i & 1) == 0 ? now : null,
                ExternalId = guid,
            });
        }

        return products;
    }
}
