using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Endpoints;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class PurchaseEndpoints
{
    private const long MaximumReceiptSize = 5 * 1024 * 1024;
    private static readonly JsonSerializerOptions PurchaseJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static RouteGroupBuilder MapPurchaseEndpoints(this RouteGroupBuilder api)
    {
        var purchases = api.MapGroup("/purchases")
            .WithTags("Inventory - Purchases")
            .RequireAuthorization("Manager");

        purchases.MapGet("/", async Task<IResult> (
                Guid? branchId,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                return TypedResults.Ok(await service.GetPurchasesAsync(scopedBranchId, cancellationToken));
            })
            .WithName("GetPurchases")
            .WithSummary("List purchases and their itemized receipts.")
            .WithDescription("Owners may filter by branchId or omit it to view all branches. Admins and employees are restricted to their assigned branch.")
            .Produces<IReadOnlyList<PurchaseResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        purchases.MapGet("/{id:guid}", async Task<Results<Ok<PurchaseResponse>, ForbidHttpResult, NotFound>> (
                Guid id,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                var purchase = await service.GetPurchaseByIdAsync(id, scopedBranchId, cancellationToken);
                return purchase is null ? TypedResults.NotFound() : TypedResults.Ok(purchase);
            })
            .WithName("GetPurchaseById")
            .WithSummary("Get a purchase by ID.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        purchases.MapPost("/", async Task<IResult> (
                HttpRequest httpRequest,
                HttpContext context,
                IWebHostEnvironment environment,
                IValidator<CreatePurchaseRequest> validator,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!httpRequest.HasFormContentType)
                {
                    return TypedResults.Problem(
                        title: "Invalid request",
                        detail: "Submit multipart/form-data with a JSON 'request' field and optional 'receipt' file.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                IFormCollection form;
                try
                {
                    form = await httpRequest.ReadFormAsync(cancellationToken);
                }
                catch (InvalidDataException)
                {
                    return TypedResults.Problem(
                        title: "Request too large",
                        detail: "The multipart purchase request exceeds the 6 MB limit.",
                        statusCode: StatusCodes.Status413PayloadTooLarge);
                }
                CreatePurchaseRequest? request;
                try
                {
                    request = JsonSerializer.Deserialize<CreatePurchaseRequest>(
                        form["request"].ToString(),
                        PurchaseJsonOptions);
                }
                catch (JsonException)
                {
                    return TypedResults.Problem(
                        title: "Invalid purchase payload",
                        detail: "The 'request' form field must contain a valid purchase JSON object.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                if (request is null)
                {
                    return TypedResults.Problem(
                        title: "Invalid purchase payload",
                        detail: "The 'request' form field is required.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                var validation = await validator.ValidateAsync(request, cancellationToken);
                if (!validation.IsValid)
                {
                    var errors = validation.Errors
                        .GroupBy(failure => failure.PropertyName)
                        .ToDictionary(
                            group => group.Key,
                            group => group.Select(failure => failure.ErrorMessage).ToArray());
                    return TypedResults.ValidationProblem(errors);
                }

                if (!BranchAccess.TryResolve(context.User, request.BranchId, out _)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }

                var receipt = form.Files.GetFile("receipt");
                if (receipt is not null
                    && (receipt.Length == 0
                        || receipt.Length > MaximumReceiptSize
                        || !IsSupportedImageType(receipt.ContentType)
                        || !await HasSupportedImageSignatureAsync(receipt, cancellationToken)))
                {
                    return TypedResults.Problem(
                        title: "Invalid receipt image",
                        detail: "Receipt must be a non-empty JPEG, PNG, or WebP image up to 5 MB.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                string? receiptUrl = null;
                string? receiptPath = null;
                if (receipt is not null)
                {
                    (receiptUrl, receiptPath) = await SaveReceiptAsync(receipt, environment, cancellationToken);
                }

                try
                {
                    var purchase = await service.CreatePurchaseAsync(
                        request,
                        userId,
                        receiptUrl,
                        cancellationToken);
                    return TypedResults.Created($"/api/v1/purchases/{purchase.Id}", purchase);
                }
                catch
                {
                    if (receiptPath is not null && File.Exists(receiptPath))
                    {
                        File.Delete(receiptPath);
                    }
                    throw;
                }
            })
            .WithName("CreatePurchase")
            .WithSummary("Create a multi-item purchase, receive its stock, and optionally attach a receipt.")
            .WithDescription("Send multipart/form-data. The 'request' field contains CreatePurchaseRequest JSON; an optional 'receipt' field accepts JPEG, PNG, or WebP up to 5 MB.")
            .Produces<PurchaseResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }

    private static bool IsSupportedImageType(string contentType) =>
        contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase);

    private static async Task<bool> HasSupportedImageSignatureAsync(
        IFormFile receipt,
        CancellationToken cancellationToken)
    {
        var header = new byte[12];
        await using var stream = receipt.OpenReadStream();
        var bytesRead = await stream.ReadAsync(header.AsMemory(), cancellationToken);
        if (receipt.ContentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }
        if (receipt.ContentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
        {
            return bytesRead >= 8
                && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }
        return receipt.ContentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase)
            && bytesRead >= 12
            && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
            && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;
    }

    private static async Task<(string Url, string Path)> SaveReceiptAsync(
        IFormFile receipt,
        IWebHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        var extension = receipt.ContentType.ToLowerInvariant() switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => throw new ArgumentException("Unsupported receipt image type.")
        };
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var directory = Path.Combine(environment.ContentRootPath, "wwwroot", "uploads", "receipts");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName);
        try
        {
            await using var stream = new FileStream(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous);
            await receipt.CopyToAsync(stream, cancellationToken);
        }
        catch
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            throw;
        }

        return ($"/uploads/receipts/{fileName}", path);
    }
}
