using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (!await dbContext.Users.AnyAsync(cancellationToken))
        {
            var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var ownerPassword = configuration["BootstrapUsers:OwnerPassword"];
            if (string.IsNullOrWhiteSpace(ownerPassword))
            {
                throw new InvalidOperationException(
                    "No users exist. Set BootstrapUsers:OwnerPassword to create the initial Owner account.");
            }

            var ownerUsername = (configuration["BootstrapUsers:OwnerUsername"] ?? "owner")
                .Trim()
                .ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(ownerUsername))
            {
                throw new InvalidOperationException("BootstrapUsers:OwnerUsername cannot be empty.");
            }

            var ownerFullName = configuration["BootstrapUsers:OwnerFullName"] ?? "Owner Razen";
            dbContext.Users.Add(new User
            {
                Username = ownerUsername,
                FullName = ownerFullName,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(ownerPassword),
                Role = UserRole.Owner,
                IsActive = true
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var branchesByName = (await dbContext.Branches.ToListAsync(cancellationToken))
            .GroupBy(branch => branch.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var operationalBranches = new[]
        {
            EnsureBranch(
                branchesByName,
                dbContext,
                "Cabang Sirojul Munir",
                "Jl. Sirojul Munir (Jam Operasional: 07:00 - 19:00 / Jam 7 pagi - 7 sore)"),
            EnsureBranch(
                branchesByName,
                dbContext,
                "Cabang H. Misan",
                "Jl. H. Misan (Jam Operasional: 07:00 - 19:00 / Jam 7 pagi - 7 malam)")
        };

        var categoriesByName = (await dbContext.ProductCategories.ToListAsync(cancellationToken))
            .GroupBy(category => category.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var categoryNames = new[]
        {
            "Fried Chicken",
            "Ayam Geprek Sambal Merah",
            "Ayam Geprek Saus BBQ",
            "Ayam Geprek Saus Keju",
            "Paket Nasi Fried Chicken",
            "Paket Nasi Ayam Geprek Sambal Merah",
            "Paket Nasi Ayam Geprek Saus BBQ",
            "Paket Nasi Ayam Geprek Saus Keju",
            "Tambahan Toping",
            "Es Teh Razen"
        };
        foreach (var categoryName in categoryNames)
        {
            if (categoriesByName.ContainsKey(categoryName)) continue;
            var category = new ProductCategory { Name = categoryName, IsActive = true };
            dbContext.ProductCategories.Add(category);
            categoriesByName.Add(categoryName, category);
        }

        var unitsByName = (await dbContext.Units.ToListAsync(cancellationToken))
            .GroupBy(unit => unit.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        foreach (var unitName in new[] { "kg", "liter", "pcs", "pack", "gram", "bungkus" })
        {
            if (unitsByName.ContainsKey(unitName)) continue;
            var unit = new Unit { Name = unitName };
            dbContext.Units.Add(unit);
            unitsByName.Add(unitName, unit);
        }

        var productsByName = (await dbContext.Products
                .Select(product => product.Name)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        var products = new (string Name, decimal Price, string Category)[]
        {
            ("Fried Chicken - Paha Bawah/Sayap", 9000m, "Fried Chicken"),
            ("Fried Chicken - Paha Atas/Dada", 11000m, "Fried Chicken"),
            ("Ayam Geprek Sambal Merah - Paha Bawah/Sayap", 13000m, "Ayam Geprek Sambal Merah"),
            ("Ayam Geprek Sambal Merah - Paha Atas/Dada", 15000m, "Ayam Geprek Sambal Merah"),
            ("Ayam Geprek Saus BBQ - Paha Bawah/Sayap", 13000m, "Ayam Geprek Saus BBQ"),
            ("Ayam Geprek Saus BBQ - Paha Atas/Dada", 15000m, "Ayam Geprek Saus BBQ"),
            ("Ayam Geprek Saus Keju - Paha Bawah/Sayap", 13000m, "Ayam Geprek Saus Keju"),
            ("Ayam Geprek Saus Keju - Paha Atas/Dada", 15000m, "Ayam Geprek Saus Keju"),
            ("Paket Nasi Fried Chicken - Paha Bawah/Sayap + Nasi", 13000m, "Paket Nasi Fried Chicken"),
            ("Paket Nasi Fried Chicken - Paha Atas/Dada + Nasi", 15000m, "Paket Nasi Fried Chicken"),
            ("Paket Nasi Ayam Geprek Sambal Merah - Paha Bawah/Sayap + Nasi", 17000m, "Paket Nasi Ayam Geprek Sambal Merah"),
            ("Paket Nasi Ayam Geprek Sambal Merah - Paha Atas/Dada + Nasi", 19000m, "Paket Nasi Ayam Geprek Sambal Merah"),
            ("Paket Nasi Ayam Geprek Saus BBQ - Paha Bawah/Sayap + Nasi", 17000m, "Paket Nasi Ayam Geprek Saus BBQ"),
            ("Paket Nasi Ayam Geprek Saus BBQ - Paha Atas/Dada + Nasi", 19000m, "Paket Nasi Ayam Geprek Saus BBQ"),
            ("Paket Nasi Ayam Geprek Saus Keju - Paha Bawah/Sayap + Nasi", 17000m, "Paket Nasi Ayam Geprek Saus Keju"),
            ("Paket Nasi Ayam Geprek Saus Keju - Paha Atas/Dada + Nasi", 19000m, "Paket Nasi Ayam Geprek Saus Keju"),
            ("Sambal Geprek", 4000m, "Tambahan Toping"),
            ("Saus BBQ", 4000m, "Tambahan Toping"),
            ("Saus Keju", 4000m, "Tambahan Toping"),
            ("Nasi", 4000m, "Tambahan Toping"),
            ("Es Teh Original (Cabang Sirojul Munir)", 5000m, "Es Teh Razen"),
            ("Es Teh Hijau (Cabang Sirojul Munir)", 5000m, "Es Teh Razen"),
            ("Es Teh Original Besar (Cabang H. Misan)", 5000m, "Es Teh Razen"),
            ("Es Teh Hijau Besar (Cabang H. Misan)", 5000m, "Es Teh Razen"),
            ("Es Teh Original Kecil (Cabang H. Misan)", 3000m, "Es Teh Razen"),
            ("Es Teh Hijau Kecil (Cabang H. Misan)", 3000m, "Es Teh Razen")
        };
        foreach (var product in products)
        {
            if (!productsByName.Add(product.Name)) continue;
            dbContext.Products.Add(new Product
            {
                Name = product.Name,
                Price = product.Price,
                CategoryId = categoriesByName[product.Category].Id,
                IsActive = true
            });
        }

        var rawMaterialsByNameAndUnit = (await dbContext.RawMaterials
                .Include(material => material.Unit)
                .ToListAsync(cancellationToken))
            .GroupBy(material => material.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var rawMaterials = new (string Name, string Unit)[]
        {
            ("Ayam", "kg"),
            ("Minyak", "liter"),
            ("Tepung", "kg"),
            ("Sambal", "kg"),
            ("Package / Kemasan", "pcs"),
            ("Batu Es", "pack"),
            ("Bumbu", "kg"),
            ("Lainnya", "pcs")
        };
        foreach (var material in rawMaterials)
        {
            if (rawMaterialsByNameAndUnit.ContainsKey(material.Name)) continue;
            var rawMaterial = new RawMaterial
            {
                Name = material.Name,
                UnitId = unitsByName[material.Unit].Id
            };
            dbContext.RawMaterials.Add(rawMaterial);
            rawMaterialsByNameAndUnit.Add(material.Name, rawMaterial);
        }

        var branchStocksByLocation = (await dbContext.BranchStocks
                .Select(stock => new { stock.BranchId, stock.RawMaterialId })
                .ToListAsync(cancellationToken))
            .Select(stock => (stock.BranchId, stock.RawMaterialId))
            .ToHashSet();
        foreach (var branch in operationalBranches)
        foreach (var material in rawMaterialsByNameAndUnit.Values)
        {
            if (!branchStocksByLocation.Add((branch.Id, material.Id))) continue;
            dbContext.BranchStocks.Add(new BranchStock
            {
                BranchId = branch.Id,
                RawMaterialId = material.Id,
                CurrentStock = 0m,
                AverageCost = 0m
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static Branch EnsureBranch(
        IDictionary<string, Branch> branchesByName,
        AppDbContext dbContext,
        string name,
        string address)
    {
        if (branchesByName.TryGetValue(name, out var existingBranch)) return existingBranch;

        var branch = new Branch { Name = name, Address = address, IsActive = true };
        dbContext.Branches.Add(branch);
        branchesByName.Add(name, branch);
        return branch;
    }
}
