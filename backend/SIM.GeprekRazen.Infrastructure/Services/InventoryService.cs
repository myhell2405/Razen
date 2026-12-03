using System.Data;
using Microsoft.EntityFrameworkCore;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Exceptions;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Domain.Enums;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

public sealed class InventoryService(AppDbContext dbContext) : IInventoryService
{
    private const decimal MaximumStockQuantity = 999_999_999.999m;
    private const decimal MaximumMoneyAmount = 9_999_999_999.99m;

    public async Task<IReadOnlyList<BranchStockResponse>> GetStocksAsync(
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var branchQuery = dbContext.Branches.AsNoTracking();
        if (branchId.HasValue)
        {
            branchQuery = branchQuery.Where(branch => branch.Id == branchId.Value);
        }

        var branches = await branchQuery.OrderBy(branch => branch.Name).ToListAsync(cancellationToken);
        var materials = await dbContext.RawMaterials.AsNoTracking()
            .Include(material => material.Unit)
            .OrderBy(material => material.Name)
            .ToListAsync(cancellationToken);
        var branchIds = branches.Select(branch => branch.Id).ToArray();
        var balances = await dbContext.BranchStocks.AsNoTracking()
            .Where(stock => branchIds.Contains(stock.BranchId))
            .ToDictionaryAsync(stock => (stock.BranchId, stock.RawMaterialId), cancellationToken);

        var responses = new List<BranchStockResponse>(branches.Count * materials.Count);
        foreach (var branch in branches)
        {
            foreach (var material in materials)
            {
                balances.TryGetValue((branch.Id, material.Id), out var stock);
                responses.Add(ToStockResponse(branch, material, stock));
            }
        }
        return responses;
    }

    public async Task<IReadOnlyList<StockMovementResponse>> GetMovementsAsync(
        Guid? branchId,
        Guid? rawMaterialId,
        Guid? referenceId,
        CancellationToken cancellationToken)
    {
        var movements = dbContext.StockMovements.AsNoTracking()
            .Include(movement => movement.Branch)
            .Include(movement => movement.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Include(movement => movement.User)
            .AsQueryable();
        if (branchId.HasValue)
        {
            movements = movements.Where(movement => movement.BranchId == branchId.Value);
        }
        if (rawMaterialId.HasValue)
        {
            movements = movements.Where(movement => movement.RawMaterialId == rawMaterialId.Value);
        }
        if (referenceId.HasValue)
        {
            movements = movements.Where(movement => movement.ReferenceId == referenceId.Value);
        }

        return (await movements.OrderByDescending(movement => movement.CreatedAt)
                .ToListAsync(cancellationToken))
            .Select(ToMovementResponse)
            .ToList();
    }

    public async Task<StockMovementResponse?> GetMovementByIdAsync(
        Guid id,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StockMovements.AsNoTracking()
            .Include(movement => movement.Branch)
            .Include(movement => movement.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Include(movement => movement.User)
            .Where(movement => movement.Id == id);
        if (branchId.HasValue)
        {
            query = query.Where(movement => movement.BranchId == branchId.Value);
        }
        var movement = await query.SingleOrDefaultAsync(cancellationToken);
        return movement is null ? null : ToMovementResponse(movement);
    }

    public async Task<IReadOnlyList<PurchaseResponse>> GetPurchasesAsync(
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var purchases = dbContext.Purchases.AsNoTracking()
            .Include(purchase => purchase.Branch)
            .Include(purchase => purchase.User)
            .Include(purchase => purchase.Items)
            .ThenInclude(item => item.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Include(purchase => purchase.Items)
            .ThenInclude(item => item.Unit)
            .AsQueryable();
        if (branchId.HasValue)
        {
            purchases = purchases.Where(purchase => purchase.BranchId == branchId.Value);
        }

        return (await purchases.OrderByDescending(purchase => purchase.PurchaseDate)
                .ToListAsync(cancellationToken))
            .Select(ToPurchaseResponse)
            .ToList();
    }

    public async Task<PurchaseResponse?> GetPurchaseByIdAsync(
        Guid id,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Purchases.AsNoTracking()
            .Include(purchase => purchase.Branch)
            .Include(purchase => purchase.User)
            .Include(purchase => purchase.Items)
            .ThenInclude(item => item.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Include(purchase => purchase.Items)
            .ThenInclude(item => item.Unit)
            .Where(purchase => purchase.Id == id);
        if (branchId.HasValue)
        {
            query = query.Where(purchase => purchase.BranchId == branchId.Value);
        }
        var purchase = await query.SingleOrDefaultAsync(cancellationToken);
        return purchase is null ? null : ToPurchaseResponse(purchase);
    }

    public async Task<PurchaseResponse> CreatePurchaseAsync(
        CreatePurchaseRequest request,
        Guid userId,
        string? receiptImageUrl,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var branch = await GetActiveBranchAsync(request.BranchId, cancellationToken);
        var user = await GetActiveUserAsync(userId, cancellationToken);
        var materialIds = request.Items.Select(item => item.RawMaterialId).ToArray();
        var unitIds = request.Items.Select(item => item.UnitId).ToArray();
        var materials = await dbContext.RawMaterials
            .Include(material => material.Unit)
            .Where(material => materialIds.Contains(material.Id))
            .ToDictionaryAsync(material => material.Id, cancellationToken);
        var units = await dbContext.Units
            .Where(unit => unitIds.Contains(unit.Id))
            .ToDictionaryAsync(unit => unit.Id, cancellationToken);

        var purchase = new Purchase
        {
            BranchId = branch.Id,
            Branch = branch,
            UserId = user.Id,
            User = user,
            SupplierName = CleanOptional(request.SupplierName),
            PurchaseDate = request.PurchaseDate.UtcDateTime,
            PaymentMethod = request.PaymentMethod,
            ReceiptImageUrl = receiptImageUrl,
            Notes = CleanOptional(request.Notes),
            CreatedAt = DateTime.UtcNow
        };

        foreach (var item in request.Items)
        {
            if (!materials.TryGetValue(item.RawMaterialId, out var material))
            {
                throw new KeyNotFoundException("One or more selected raw materials were not found.");
            }
            if (!units.TryGetValue(item.UnitId, out var unit))
            {
                throw new KeyNotFoundException("One or more selected units were not found.");
            }
            if (unit.Id != material.UnitId)
            {
                throw new ArgumentException(
                    $"Purchase unit for '{material.Name}' must match its configured stock unit ({material.Unit.Name}).");
            }

            var stock = await FindOrCreateStockAsync(branch.Id, material.Id, cancellationToken);
            var previousQuantity = stock.CurrentStock;
            var incomingQuantity = item.Quantity;
            var subtotal = decimal.Round(
                incomingQuantity * item.UnitPrice,
                2,
                MidpointRounding.AwayFromZero);
            var nextQuantity = previousQuantity + incomingQuantity;
            if (nextQuantity > MaximumStockQuantity)
            {
                throw new ArgumentException($"The resulting stock for '{material.Name}' exceeds the supported range.");
            }
            if (subtotal > MaximumMoneyAmount || purchase.TotalAmount + subtotal > MaximumMoneyAmount)
            {
                throw new ArgumentException("The purchase total exceeds the supported amount range.");
            }
            stock.AverageCost = nextQuantity == 0
                ? 0
                : decimal.Round(
                    ((previousQuantity * stock.AverageCost) + (incomingQuantity * item.UnitPrice)) / nextQuantity,
                    2,
                    MidpointRounding.AwayFromZero);
            stock.CurrentStock = nextQuantity;
            stock.UpdatedAt = DateTime.UtcNow;
            purchase.TotalAmount += subtotal;

            purchase.Items.Add(new PurchaseItem
            {
                RawMaterialId = material.Id,
                RawMaterial = material,
                UnitId = unit.Id,
                Unit = unit,
                Quantity = incomingQuantity,
                UnitPrice = item.UnitPrice,
                Subtotal = subtotal
            });
        }

        purchase.TotalAmount = decimal.Round(purchase.TotalAmount, 2, MidpointRounding.AwayFromZero);
        dbContext.Purchases.Add(purchase);
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var item in purchase.Items)
        {
            dbContext.StockMovements.Add(new StockMovement
            {
                BranchId = branch.Id,
                Branch = branch,
                RawMaterialId = item.RawMaterialId,
                RawMaterial = item.RawMaterial,
                UserId = user.Id,
                User = user,
                MovementType = StockMovementType.PURCHASE_IN,
                Quantity = item.Quantity,
                UnitCost = item.UnitPrice,
                ReferenceId = purchase.Id,
                Notes = $"Pembelian {purchase.Id}",
                CreatedAt = DateTime.UtcNow
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToPurchaseResponse(purchase);
    }

    public async Task<StockAdjustmentResponse> CreateAdjustmentAsync(
        CreateStockAdjustmentRequest request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var branch = await GetActiveBranchAsync(request.BranchId, cancellationToken);
        var user = await GetActiveUserAsync(userId, cancellationToken);
        var material = await dbContext.RawMaterials
            .SingleOrDefaultAsync(value => value.Id == request.RawMaterialId, cancellationToken)
            ?? throw new KeyNotFoundException("The selected raw material was not found.");
        var stock = await dbContext.BranchStocks.SingleOrDefaultAsync(
            value => value.BranchId == branch.Id && value.RawMaterialId == material.Id,
            cancellationToken);
        if (stock is null || stock.CurrentStock < request.Quantity)
        {
            throw new ResourceConflictException("The branch does not have enough stock for this adjustment.");
        }

        stock.CurrentStock -= request.Quantity;
        stock.UpdatedAt = DateTime.UtcNow;
        var movement = new StockMovement
        {
            BranchId = branch.Id,
            Branch = branch,
            RawMaterialId = material.Id,
            RawMaterial = material,
            UserId = user.Id,
            User = user,
            MovementType = request.MovementType,
            Quantity = -request.Quantity,
            UnitCost = stock.AverageCost,
            Notes = request.Reason.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        dbContext.StockMovements.Add(movement);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockAdjustmentResponse(
            movement.Id,
            movement.BranchId,
            movement.RawMaterialId,
            movement.MovementType,
            movement.Quantity,
            movement.UnitCost,
            movement.Notes!,
            UtcDateTime.ToOffset(movement.CreatedAt));
    }

    public async Task<ProductionConsumptionResponse> CreateProductionConsumptionAsync(
        CreateProductionConsumptionRequest request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var branch = await GetActiveBranchAsync(request.BranchId, cancellationToken);
        var user = await GetActiveUserAsync(userId, cancellationToken);
        var product = await dbContext.Products
            .Include(value => value.Recipes)
            .ThenInclude(recipe => recipe.RawMaterial)
            .ThenInclude(material => material.Unit)
            .SingleOrDefaultAsync(value => value.Id == request.ProductId, cancellationToken)
            ?? throw new KeyNotFoundException("The selected product was not found.");
        if (!product.IsActive)
        {
            throw new ResourceConflictException("Inactive products cannot be produced.");
        }
        if (product.Recipes.Count == 0)
        {
            throw new ResourceConflictException(
                "Production consumption requires a recipe configured by an Owner or Admin.");
        }

        var materialIds = product.Recipes.Select(recipe => recipe.RawMaterialId).ToArray();
        var stocks = await dbContext.BranchStocks
            .Where(stock => stock.BranchId == branch.Id && materialIds.Contains(stock.RawMaterialId))
            .ToDictionaryAsync(stock => stock.RawMaterialId, cancellationToken);
        var requiredQuantities = product.Recipes.ToDictionary(
            recipe => recipe.RawMaterialId,
            recipe => recipe.QuantityRequired * request.ProductQuantity);

        foreach (var (rawMaterialId, requiredQuantity) in requiredQuantities)
        {
            if (requiredQuantity > MaximumStockQuantity)
            {
                throw new ArgumentException("The production quantity exceeds the supported stock range.");
            }
            if (!stocks.TryGetValue(rawMaterialId, out var stock)
                || stock.CurrentStock < requiredQuantity)
            {
                var materialName = product.Recipes
                    .Single(recipe => recipe.RawMaterialId == rawMaterialId)
                    .RawMaterial.Name;
                throw new ResourceConflictException(
                    $"The branch does not have enough stock of '{materialName}' for this production.");
            }
        }

        var referenceId = request.ReferenceId ?? Guid.NewGuid();
        var occurredAt = DateTime.UtcNow;
        var movements = new List<StockMovement>(product.Recipes.Count);
        foreach (var recipe in product.Recipes)
        {
            var stock = stocks[recipe.RawMaterialId];
            var consumedQuantity = requiredQuantities[recipe.RawMaterialId];
            stock.CurrentStock -= consumedQuantity;
            stock.UpdatedAt = occurredAt;
            var movement = new StockMovement
            {
                BranchId = branch.Id,
                Branch = branch,
                RawMaterialId = recipe.RawMaterialId,
                RawMaterial = recipe.RawMaterial,
                UserId = user.Id,
                User = user,
                MovementType = StockMovementType.SALE_OUT,
                Quantity = -consumedQuantity,
                UnitCost = stock.AverageCost,
                ReferenceId = referenceId,
                Notes = CleanOptional(request.Notes),
                CreatedAt = occurredAt
            };
            movements.Add(movement);
            dbContext.StockMovements.Add(movement);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ProductionConsumptionResponse(
            referenceId,
            branch.Id,
            branch.Name,
            product.Id,
            product.Name,
            request.ProductQuantity,
            user.Id,
            user.FullName,
            UtcDateTime.ToOffset(occurredAt),
            movements.Select(ToMovementResponse).ToList());
    }

    public async Task<IReadOnlyList<StockOpnameResponse>> GetStockOpnamesAsync(
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var opnames = dbContext.StockOpnames.AsNoTracking()
            .Include(opname => opname.Branch)
            .Include(opname => opname.User)
            .Include(opname => opname.Items)
            .ThenInclude(item => item.RawMaterial)
            .ThenInclude(material => material.Unit)
            .AsQueryable();
        if (branchId.HasValue)
        {
            opnames = opnames.Where(opname => opname.BranchId == branchId.Value);
        }

        return (await opnames.OrderByDescending(opname => opname.OpnameDate)
                .ToListAsync(cancellationToken))
            .Select(ToStockOpnameResponse)
            .ToList();
    }

    public async Task<StockOpnameResponse?> GetStockOpnameByIdAsync(
        Guid id,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StockOpnames.AsNoTracking()
            .Include(opname => opname.Branch)
            .Include(opname => opname.User)
            .Include(opname => opname.Items)
            .ThenInclude(item => item.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Where(opname => opname.Id == id);
        if (branchId.HasValue)
        {
            query = query.Where(opname => opname.BranchId == branchId.Value);
        }
        var opname = await query.SingleOrDefaultAsync(cancellationToken);
        return opname is null ? null : ToStockOpnameResponse(opname);
    }

    public async Task<StockOpnameResponse> CreateStockOpnameAsync(
        CreateStockOpnameRequest request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var branch = await GetActiveBranchAsync(request.BranchId, cancellationToken);
        var user = await GetActiveUserAsync(userId, cancellationToken);
        var materialIds = request.Items.Select(item => item.RawMaterialId).ToArray();
        var materials = await dbContext.RawMaterials
            .Include(material => material.Unit)
            .Where(material => materialIds.Contains(material.Id))
            .ToDictionaryAsync(material => material.Id, cancellationToken);
        var opname = new StockOpname
        {
            BranchId = branch.Id,
            Branch = branch,
            UserId = user.Id,
            User = user,
            OpnameDate = request.OpnameDate.UtcDateTime,
            Notes = CleanOptional(request.Notes),
            CreatedAt = DateTime.UtcNow
        };

        foreach (var item in request.Items)
        {
            if (!materials.TryGetValue(item.RawMaterialId, out var material))
            {
                throw new KeyNotFoundException("One or more selected raw materials were not found.");
            }

            var stock = await FindOrCreateStockAsync(branch.Id, material.Id, cancellationToken);
            var systemStock = stock.CurrentStock;
            var difference = item.PhysicalStock - systemStock;
            if (difference != 0 && string.IsNullOrWhiteSpace(item.Reason))
            {
                throw new ArgumentException($"A reason is required for the variance of '{material.Name}'.");
            }
            stock.CurrentStock = item.PhysicalStock;
            stock.UpdatedAt = DateTime.UtcNow;
            var opnameItem = new StockOpnameItem
            {
                RawMaterialId = material.Id,
                RawMaterial = material,
                SystemStock = systemStock,
                PhysicalStock = item.PhysicalStock,
                Difference = difference,
                Reason = CleanOptional(item.Reason) ?? "Tidak ada selisih"
            };
            opname.Items.Add(opnameItem);

            if (difference != 0)
            {
                dbContext.StockMovements.Add(new StockMovement
                {
                    BranchId = branch.Id,
                    Branch = branch,
                    RawMaterialId = material.Id,
                    RawMaterial = material,
                    UserId = user.Id,
                    User = user,
                    MovementType = StockMovementType.OPNAME_ADJUST,
                    Quantity = difference,
                    UnitCost = stock.AverageCost,
                    ReferenceId = opname.Id,
                    Notes = opnameItem.Reason,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        dbContext.StockOpnames.Add(opname);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToStockOpnameResponse(opname);
    }

    public async Task<IReadOnlyList<StockTransferResponse>> GetStockTransfersAsync(
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var transfers = dbContext.StockTransfers.AsNoTracking()
            .Include(transfer => transfer.FromBranch)
            .Include(transfer => transfer.ToBranch)
            .Include(transfer => transfer.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Include(transfer => transfer.SentByUser)
            .Include(transfer => transfer.ReceivedByUser)
            .AsQueryable();
        if (branchId.HasValue)
        {
            transfers = transfers.Where(transfer =>
                transfer.FromBranchId == branchId.Value || transfer.ToBranchId == branchId.Value);
        }

        return (await transfers.OrderByDescending(transfer => transfer.TransferDate)
                .ToListAsync(cancellationToken))
            .Select(ToStockTransferResponse)
            .ToList();
    }

    public async Task<StockTransferResponse?> GetStockTransferByIdAsync(
        Guid id,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StockTransfers.AsNoTracking()
            .Include(transfer => transfer.FromBranch)
            .Include(transfer => transfer.ToBranch)
            .Include(transfer => transfer.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Include(transfer => transfer.SentByUser)
            .Include(transfer => transfer.ReceivedByUser)
            .Where(transfer => transfer.Id == id);
        if (branchId.HasValue)
        {
            query = query.Where(transfer =>
                transfer.FromBranchId == branchId.Value || transfer.ToBranchId == branchId.Value);
        }
        var transfer = await query.SingleOrDefaultAsync(cancellationToken);
        return transfer is null ? null : ToStockTransferResponse(transfer);
    }

    public async Task<StockTransferResponse> CreateStockTransferAsync(
        CreateStockTransferRequest request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var fromBranch = await GetActiveBranchAsync(request.FromBranchId, cancellationToken);
        var toBranch = await GetActiveBranchAsync(request.ToBranchId, cancellationToken);
        var user = await GetActiveUserAsync(userId, cancellationToken);
        var material = await dbContext.RawMaterials
            .Include(value => value.Unit)
            .SingleOrDefaultAsync(value => value.Id == request.RawMaterialId, cancellationToken)
            ?? throw new KeyNotFoundException("The selected raw material was not found.");
        var sourceStock = await dbContext.BranchStocks.SingleOrDefaultAsync(
            stock => stock.BranchId == fromBranch.Id && stock.RawMaterialId == material.Id,
            cancellationToken);
        if (sourceStock is null || sourceStock.CurrentStock < request.Quantity)
        {
            throw new ResourceConflictException("The source branch does not have enough stock for this transfer.");
        }

        var transfer = new StockTransfer
        {
            FromBranchId = fromBranch.Id,
            FromBranch = fromBranch,
            ToBranchId = toBranch.Id,
            ToBranch = toBranch,
            RawMaterialId = material.Id,
            RawMaterial = material,
            Quantity = request.Quantity,
            Status = StockTransferStatus.PENDING,
            SentByUserId = user.Id,
            SentByUser = user,
            TransferDate = DateTime.UtcNow,
            Notes = CleanOptional(request.Notes)
        };
        sourceStock.CurrentStock -= request.Quantity;
        sourceStock.UpdatedAt = DateTime.UtcNow;
        dbContext.StockTransfers.Add(transfer);
        dbContext.StockMovements.Add(new StockMovement
        {
            BranchId = fromBranch.Id,
            Branch = fromBranch,
            RawMaterialId = material.Id,
            RawMaterial = material,
            UserId = user.Id,
            User = user,
            MovementType = StockMovementType.TRANSFER_OUT,
            Quantity = -request.Quantity,
            UnitCost = sourceStock.AverageCost,
            ReferenceId = transfer.Id,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToStockTransferResponse(transfer);
    }

    public async Task<StockTransferResponse> ReceiveStockTransferAsync(
        Guid transferId,
        Guid userId,
        Guid? allowedBranchId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var transfer = await dbContext.StockTransfers
            .Include(value => value.FromBranch)
            .Include(value => value.ToBranch)
            .Include(value => value.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Include(value => value.SentByUser)
            .Include(value => value.ReceivedByUser)
            .SingleOrDefaultAsync(value => value.Id == transferId, cancellationToken)
            ?? throw new KeyNotFoundException("The stock transfer was not found.");
        if (allowedBranchId.HasValue && transfer.ToBranchId != allowedBranchId.Value)
        {
            throw new BranchAccessDeniedException("Only the destination branch can confirm this transfer.");
        }
        if (transfer.Status != StockTransferStatus.PENDING)
        {
            throw new ResourceConflictException("Only pending transfers can be received.");
        }

        var user = await GetActiveUserAsync(userId, cancellationToken);
        var destinationStock = await FindOrCreateStockAsync(
            transfer.ToBranchId,
            transfer.RawMaterialId,
            cancellationToken);
        var outgoingMovement = await dbContext.StockMovements.SingleOrDefaultAsync(
            movement => movement.ReferenceId == transfer.Id
                && movement.MovementType == StockMovementType.TRANSFER_OUT,
            cancellationToken)
            ?? throw new ResourceConflictException("The source stock movement for this transfer is missing.");
        var previousQuantity = destinationStock.CurrentStock;
        var nextQuantity = previousQuantity + transfer.Quantity;
        if (nextQuantity > MaximumStockQuantity)
        {
            throw new ResourceConflictException("The destination branch stock exceeds the supported range.");
        }
        destinationStock.AverageCost = nextQuantity == 0
            ? 0
            : decimal.Round(
                ((previousQuantity * destinationStock.AverageCost)
                    + (transfer.Quantity * outgoingMovement.UnitCost)) / nextQuantity,
                2,
                MidpointRounding.AwayFromZero);
        destinationStock.CurrentStock = nextQuantity;
        destinationStock.UpdatedAt = DateTime.UtcNow;

        transfer.Status = StockTransferStatus.RECEIVED;
        transfer.ReceivedByUserId = user.Id;
        transfer.ReceivedByUser = user;
        dbContext.StockMovements.Add(new StockMovement
        {
            BranchId = transfer.ToBranchId,
            Branch = transfer.ToBranch,
            RawMaterialId = transfer.RawMaterialId,
            RawMaterial = transfer.RawMaterial,
            UserId = user.Id,
            User = user,
            MovementType = StockMovementType.TRANSFER_IN,
            Quantity = transfer.Quantity,
            UnitCost = outgoingMovement.UnitCost,
            ReferenceId = transfer.Id,
            Notes = transfer.Notes,
            CreatedAt = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToStockTransferResponse(transfer);
    }

    private async Task<Branch> GetActiveBranchAsync(Guid branchId, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.SingleOrDefaultAsync(
            value => value.Id == branchId,
            cancellationToken)
            ?? throw new KeyNotFoundException("The selected branch was not found.");
        if (!branch.IsActive)
        {
            throw new ResourceConflictException("The selected branch is inactive.");
        }
        return branch;
    }

    private async Task<User> GetActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleOrDefaultAsync(
            value => value.Id == userId,
            cancellationToken)
            ?? throw new KeyNotFoundException("The authenticated user was not found.");
        if (!user.IsActive)
        {
            throw new BranchAccessDeniedException("The authenticated user is inactive.");
        }
        return user;
    }

    private async Task<BranchStock> FindOrCreateStockAsync(
        Guid branchId,
        Guid rawMaterialId,
        CancellationToken cancellationToken)
    {
        var stock = await dbContext.BranchStocks.SingleOrDefaultAsync(
            value => value.BranchId == branchId && value.RawMaterialId == rawMaterialId,
            cancellationToken);
        if (stock is not null)
        {
            return stock;
        }

        stock = new BranchStock
        {
            BranchId = branchId,
            RawMaterialId = rawMaterialId,
            CurrentStock = 0,
            AverageCost = 0,
            UpdatedAt = DateTime.UtcNow
        };
        dbContext.BranchStocks.Add(stock);
        return stock;
    }

    private static string? CleanOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static BranchStockResponse ToStockResponse(
        Branch branch,
        RawMaterial material,
        BranchStock? stock) =>
        new(
            stock?.Id,
            branch.Id,
            branch.Name,
            material.Id,
            material.Name,
            material.UnitId,
            material.Unit.Name,
            stock?.CurrentStock ?? 0,
            material.MinimumStock,
            stock?.AverageCost ?? 0,
            (stock?.CurrentStock ?? 0) <= material.MinimumStock,
            stock is null ? null : UtcDateTime.ToOffset(stock.UpdatedAt));

    private static StockMovementResponse ToMovementResponse(StockMovement movement) =>
        new(
            movement.Id,
            movement.BranchId,
            movement.Branch.Name,
            movement.RawMaterialId,
            movement.RawMaterial.Name,
            movement.RawMaterial.Unit.Name,
            movement.UserId,
            movement.User.FullName,
            movement.MovementType,
            movement.Quantity,
            movement.UnitCost,
            movement.ReferenceId,
            movement.Notes,
            UtcDateTime.ToOffset(movement.CreatedAt));

    private static PurchaseResponse ToPurchaseResponse(Purchase purchase) =>
        new(
            purchase.Id,
            purchase.BranchId,
            purchase.Branch.Name,
            purchase.UserId,
            purchase.User.FullName,
            purchase.SupplierName,
            UtcDateTime.ToOffset(purchase.PurchaseDate),
            purchase.PaymentMethod,
            purchase.TotalAmount,
            purchase.ReceiptImageUrl,
            purchase.Notes,
            UtcDateTime.ToOffset(purchase.CreatedAt),
            purchase.Items.Select(item => new PurchaseItemResponse(
                    item.Id,
                    item.RawMaterialId,
                    item.RawMaterial.Name,
                    item.UnitId,
                    item.Unit.Name,
                    item.Quantity,
                    item.UnitPrice,
                    item.Subtotal))
                .ToList());

    private static StockOpnameResponse ToStockOpnameResponse(StockOpname opname) =>
        new(
            opname.Id,
            opname.BranchId,
            opname.Branch.Name,
            opname.UserId,
            opname.User.FullName,
            UtcDateTime.ToOffset(opname.OpnameDate),
            opname.Notes,
            UtcDateTime.ToOffset(opname.CreatedAt),
            opname.Items.Select(item => new StockOpnameItemResponse(
                    item.Id,
                    item.RawMaterialId,
                    item.RawMaterial.Name,
                    item.RawMaterial.Unit.Name,
                    item.SystemStock,
                    item.PhysicalStock,
                    item.Difference,
                    item.Reason))
                .ToList());

    private static StockTransferResponse ToStockTransferResponse(StockTransfer transfer) =>
        new(
            transfer.Id,
            transfer.FromBranchId,
            transfer.FromBranch.Name,
            transfer.ToBranchId,
            transfer.ToBranch.Name,
            transfer.RawMaterialId,
            transfer.RawMaterial.Name,
            transfer.RawMaterial.Unit.Name,
            transfer.Quantity,
            transfer.Status,
            transfer.SentByUserId,
            transfer.SentByUser.FullName,
            transfer.ReceivedByUserId,
            transfer.ReceivedByUser?.FullName,
            UtcDateTime.ToOffset(transfer.TransferDate),
            transfer.Notes);
}
