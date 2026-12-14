namespace SIM.GeprekRazen.Api.Endpoints;

public sealed record CatalogImageResponse(string ImageUrl);

public static class CatalogImageEndpoints
{
    private const long MaximumImageSize = 5 * 1024 * 1024;

    public static RouteGroupBuilder MapCatalogImageEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/catalog-images", async Task<IResult> (
                HttpRequest request,
                IWebHostEnvironment environment,
                CancellationToken cancellationToken) =>
            {
                if (!request.HasFormContentType)
                {
                    return TypedResults.Problem(
                        title: "Format gambar tidak sesuai",
                        detail: "Pilih gambar JPG, PNG, atau WebP.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                IFormCollection form;
                try
                {
                    form = await request.ReadFormAsync(cancellationToken);
                }
                catch (InvalidDataException)
                {
                    return TypedResults.Problem(
                        title: "Gambar terlalu besar",
                        detail: "Pilih gambar yang ukurannya tidak lebih dari 5 MB.",
                        statusCode: StatusCodes.Status413PayloadTooLarge);
                }
                var image = form.Files.GetFile("image");
                if (image is null || image.Length == 0 || image.Length > MaximumImageSize
                    || !IsSupportedImageType(image.ContentType)
                    || !await HasSupportedImageSignatureAsync(image, cancellationToken))
                {
                    return TypedResults.Problem(
                        title: "Gambar tidak dapat digunakan",
                        detail: "Pilih gambar JPG, PNG, atau WebP yang ukurannya tidak lebih dari 5 MB.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                var extension = image.ContentType.ToLowerInvariant() switch
                {
                    "image/jpeg" => ".jpg",
                    "image/png" => ".png",
                    "image/webp" => ".webp",
                    _ => throw new InvalidOperationException("Unsupported catalog image type.")
                };
                var fileName = $"{Guid.NewGuid():N}{extension}";
                var directory = Path.Combine(environment.ContentRootPath, "wwwroot", "uploads", "catalog");
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, fileName);
                await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
                {
                    await image.CopyToAsync(stream, cancellationToken);
                }

                return TypedResults.Ok(new CatalogImageResponse($"/uploads/catalog/{fileName}"));
            })
            .RequireAuthorization("ManagerOwner")
            .WithName("UploadCatalogImage")
            .WithSummary("Upload a product or category image.")
            .Produces<CatalogImageResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return api;
    }

    private static bool IsSupportedImageType(string contentType) =>
        contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase);

    private static async Task<bool> HasSupportedImageSignatureAsync(
        IFormFile image,
        CancellationToken cancellationToken)
    {
        var header = new byte[12];
        await using var stream = image.OpenReadStream();
        var bytesRead = await stream.ReadAsync(header.AsMemory(), cancellationToken);
        if (image.ContentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }
        if (image.ContentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
        {
            return bytesRead >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }
        return image.ContentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase)
            && bytesRead >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
            && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;
    }
}
