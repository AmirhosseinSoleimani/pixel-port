using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PixelPort.Application;
using PixelPort.Domain;

namespace PixelPort.Api.Controllers;

public abstract class StoreControllerBase(AuthService auth) : ControllerBase
{
    protected Task<User> Customer(CancellationToken ct) => Current(false, ct);
    protected Task<User> Admin(CancellationToken ct) => Current(true, ct);
    private Task<User> Current(bool admin, CancellationToken ct)
    {
        var raw = Request.Headers["X-Session-Id"].FirstOrDefault();
        var session = Guid.TryParse(raw, out var parsed) ? parsed : (Guid?)null;
        return auth.RequireAsync(session, admin, ct);
    }
}

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth, IConfiguration configuration) : StoreControllerBase(auth)
{
    // This demo has a fixed OTP (00000); never expose account login over a public
    // interface unless the operator explicitly opts into the insecure demo mode.
    private void RequireDemoAuthEnabled() => AppValidation.Must(
        configuration.GetValue<bool>("Demo:ExplicitlyAllowInsecureAuth"),
        "Demo OTP login is disabled on this server. Configure a real SMS/OTP provider before enabling customer authentication.", 503);

    [HttpPost("otp/start")]
    public Task<OtpStartResponse> Start(OtpStartRequest request, CancellationToken ct)
    {
        RequireDemoAuthEnabled();
        return auth.StartAsync(request, ct);
    }

    [HttpPost("otp/verify")]
    public Task<LoginResponse> Verify(OtpVerifyRequest request, CancellationToken ct)
    {
        RequireDemoAuthEnabled();
        return auth.VerifyAsync(request, ct);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(await Customer(ct), ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/users")]
public sealed class UsersController(AuthService auth) : StoreControllerBase(auth)
{
    [HttpGet("me")]
    public async Task<UserDto> Me(CancellationToken ct) => AppValidation.ToDto(await Customer(ct));

    [HttpPut("me")]
    public async Task<UserDto> Update(UpdateProfileRequest request, CancellationToken ct) =>
        await auth.UpdateAsync(await Customer(ct), request, ct);
}

[ApiController]
[Route("api/home")]
public sealed class HomeController(AuthService auth, CatalogService catalog) : StoreControllerBase(auth)
{
    [HttpGet]
    public Task<HomeDto> Home([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.HomeAsync(limit, ct);
    [HttpGet("new-releases")]
    public Task<IReadOnlyList<ProductCardDto>> NewReleases([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.NewReleasesAsync(limit, ct);
    [HttpGet("recently-added")]
    public Task<IReadOnlyList<ProductCardDto>> RecentlyAdded([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.RecentlyAddedAsync(limit, ct);
    [HttpGet("discounted")]
    public Task<IReadOnlyList<ProductCardDto>> Discounted([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.DiscountedAsync(limit, ct);
    [HttpGet("biggest-discounts")]
    public Task<IReadOnlyList<ProductCardDto>> BiggestDiscounts([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.BiggestDiscountsAsync(limit, ct);
    [HttpGet("top-rated")]
    public Task<IReadOnlyList<ProductCardDto>> TopRated([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.TopRatedAsync(limit, ct);
    [HttpGet("best-sellers")]
    public Task<IReadOnlyList<ProductCardDto>> BestSellers([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.BestSellersAsync(limit, ct);
    [HttpGet("featured")]
    public Task<IReadOnlyList<ProductCardDto>> Featured([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.FeaturedAsync(limit, ct);
}

[ApiController]
[Route("api/categories")]
public sealed class CategoriesController(AuthService auth, CatalogService catalog) : StoreControllerBase(auth)
{
    [HttpGet]
    public Task<List<CategoryDto>> List(CancellationToken ct) => catalog.CategoriesAsync(ct);
}

[ApiController]
[Route("api/products")]
public sealed class ProductsController(AuthService auth, CatalogService catalog) : StoreControllerBase(auth)
{
    [HttpGet]
    public Task<PageResult<ProductCardDto>> List([FromQuery] ProductQuery query, CancellationToken ct) => catalog.SearchAsync(query, ct);

    [HttpGet("search")]
    public Task<PageResult<ProductCardDto>> Search([FromQuery] ProductQuery query, CancellationToken ct) => catalog.SearchAsync(query, ct);

    [HttpGet("filters")]
    public Task<FilterOptionsDto> Filters(CancellationToken ct) => catalog.OptionsAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<ProductDetailDto> Detail(Guid id, CancellationToken ct) => catalog.DetailAsync(id, false, ct);

    [HttpGet("{id:guid}/reviews")]
    public Task<PageResult<ReviewDto>> Reviews(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 12,
        CancellationToken ct = default) => catalog.ReviewsAsync(id, page, pageSize, ct);

    [HttpPost("{id:guid}/reviews")]
    public async Task<ReviewDto> AddReview(Guid id, ReviewInput input, CancellationToken ct) =>
        await catalog.SubmitReviewAsync(await Customer(ct), id, input, false, ct);

    [HttpPut("{id:guid}/reviews/me")]
    public async Task<ReviewDto> EditReview(Guid id, ReviewInput input, CancellationToken ct) =>
        await catalog.SubmitReviewAsync(await Customer(ct), id, input, true, ct);

    [HttpDelete("{id:guid}/reviews/me")]
    public async Task<IActionResult> DeleteReview(Guid id, CancellationToken ct)
    {
        await catalog.DeleteMyReviewAsync(await Customer(ct), id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/cart")]
public sealed class CartController(AuthService auth, CommerceService commerce) : StoreControllerBase(auth)
{
    [HttpGet]
    public async Task<CartDto> Get(CancellationToken ct) => await commerce.CartAsync(await Customer(ct), ct);

    [HttpPost("items")]
    public async Task<CartDto> Add(AddCartItemRequest input, CancellationToken ct) =>
        await commerce.AddCartAsync(await Customer(ct), input, ct);

    [HttpPut("items/{id:guid}")]
    public async Task<CartDto> Update(Guid id, UpdateCartItemRequest input, CancellationToken ct) =>
        await commerce.UpdateCartAsync(await Customer(ct), id, input, ct);

    [HttpDelete("items/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await commerce.DeleteCartAsync(await Customer(ct), id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/checkout")]
public sealed class CheckoutController(AuthService auth, CommerceService commerce) : StoreControllerBase(auth)
{
    [HttpPost]
    public async Task<OrderDto> Checkout(CancellationToken ct) => await commerce.CheckoutAsync(await Customer(ct), ct);
}

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(AuthService auth, CommerceService commerce) : StoreControllerBase(auth)
{
    [HttpGet]
    public async Task<PageResult<OrderDto>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 12,
        CancellationToken ct = default) => await commerce.OrdersAsync((await Customer(ct)).Id, page, pageSize, ct);

    [HttpGet("{id:guid}")]
    public async Task<OrderDto> Detail(Guid id, CancellationToken ct) => await commerce.OrderAsync((await Customer(ct)).Id, id, ct);

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await commerce.CancelOrderAsync(await Customer(ct), id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/payments")]
public sealed class PaymentsController(AuthService auth, CommerceService commerce) : StoreControllerBase(auth)
{
    [HttpPost("simulate")]
    public async Task<PaymentResultDto> Simulate(SimulatePaymentRequest input, CancellationToken ct) =>
        await commerce.SimulateAsync(await Customer(ct), input.OrderId, ct);

    [HttpGet("history")]
    public async Task<PageResult<PaymentDto>> History([FromQuery] int page = 1, [FromQuery] int pageSize = 12,
        CancellationToken ct = default) => await commerce.PaymentsAsync((await Customer(ct)).Id, page, pageSize, ct);
}

[ApiController]
[Route("api/library")]
public sealed class LibraryController(AuthService auth, CommerceService commerce) : StoreControllerBase(auth)
{
    [HttpGet]
    public async Task<PageResult<LibraryItemDto>> Get([FromQuery] int page = 1, [FromQuery] int pageSize = 12,
        CancellationToken ct = default) => await commerce.LibraryAsync(await Customer(ct), page, pageSize, ct);

    [HttpGet("{orderItemId:guid}")]
    public async Task<LibraryItemDto> Item(Guid orderItemId, CancellationToken ct) =>
        await commerce.LibraryItemAsync(await Customer(ct), orderItemId, ct);
}

[ApiController]
[Route("api/admin")]
public sealed class AdminController(AuthService auth, AdminService admin, CatalogService catalog,
    CommerceService commerce, IStoreDb db, IWebHostEnvironment hosting) : StoreControllerBase(auth)
{
    [HttpGet("dashboard")]
    public async Task<AdminDashboardDto> Dashboard(CancellationToken ct)
    {
        await Admin(ct);
        return await admin.DashboardAsync(ct);
    }

    [HttpGet("users")]
    public async Task<PageResult<AdminUserDto>> Users([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        await Admin(ct);
        return await admin.UsersAsync(page, pageSize, ct);
    }

    [HttpGet("products")]
    public async Task<PageResult<ProductCardDto>> Products([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        await Admin(ct);
        return await admin.ProductsAsync(page, pageSize, ct);
    }

    [HttpGet("products/{id:guid}")]
    public async Task<ProductDetailDto> Product(Guid id, CancellationToken ct)
    {
        await Admin(ct);
        return await catalog.DetailAsync(id, true, ct);
    }

    [HttpPost("products")]
    public async Task<ProductDetailDto> CreateProduct(ProductUpsertRequest input, CancellationToken ct)
    {
        await Admin(ct);
        return await admin.SaveProductAsync(null, input, ct);
    }

    [HttpPut("products/{id:guid}")]
    public async Task<ProductDetailDto> UpdateProduct(Guid id, ProductUpsertRequest input, CancellationToken ct)
    {
        await Admin(ct);
        return await admin.SaveProductAsync(id, input, ct);
    }

    [HttpDelete("products/{id:guid}")]
    public async Task<IActionResult> DeleteProduct(Guid id, CancellationToken ct)
    {
        await Admin(ct);
        await admin.DeleteProductAsync(id, ct);
        return NoContent();
    }

    [HttpPost("products/{id:guid}/offers")]
    public async Task<OfferDto> AddOffer(Guid id, OfferUpsertRequest input, CancellationToken ct)
    {
        await Admin(ct);
        return await admin.AddOfferAsync(id, input, ct);
    }

    [HttpPut("offers/{id:guid}")]
    public async Task<OfferDto> UpdateOffer(Guid id, OfferUpsertRequest input, CancellationToken ct)
    {
        await Admin(ct);
        return await admin.UpdateOfferAsync(id, input, ct);
    }

    [HttpDelete("offers/{id:guid}")]
    public async Task<IActionResult> DeleteOffer(Guid id, CancellationToken ct)
    {
        await Admin(ct);
        await admin.DeleteOfferAsync(id, ct);
        return NoContent();
    }

    [HttpPost("categories")]
    public async Task<CategoryDto> AddCategory(CategoryUpsertRequest input, CancellationToken ct)
    {
        await Admin(ct);
        return await admin.SaveCategoryAsync(null, input, ct);
    }

    [HttpPut("categories/{id:guid}")]
    public async Task<CategoryDto> UpdateCategory(Guid id, CategoryUpsertRequest input, CancellationToken ct)
    {
        await Admin(ct);
        return await admin.SaveCategoryAsync(id, input, ct);
    }

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        await Admin(ct);
        await admin.DeleteCategoryAsync(id, ct);
        return NoContent();
    }

    [HttpGet("orders")]
    public async Task<PageResult<OrderDto>> Orders([FromQuery] OrderStatus? status, [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        await Admin(ct);
        return await admin.OrdersAsync(status, from, to, page, pageSize, ct);
    }

    [HttpGet("payments")]
    public async Task<PageResult<PaymentDto>> Payments([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        await Admin(ct);
        return await commerce.PaymentsAsync(null, page, pageSize, ct);
    }

    [HttpGet("reviews")]
    public async Task<PageResult<ReviewDto>> Reviews([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        await Admin(ct);
        return await admin.ReviewsAsync(page, pageSize, ct);
    }

    [HttpDelete("reviews/{id:guid}")]
    public async Task<IActionResult> DeleteReview(Guid id, CancellationToken ct)
    {
        await Admin(ct);
        await admin.DeleteReviewAsync(id, ct);
        return NoContent();
    }

    [HttpGet("products/{id:guid}/images")]
    public async Task<IActionResult> ProductImages(Guid id, CancellationToken ct)
    {
        await Admin(ct);
        AppValidation.Must(await db.Products.AnyAsync(p => p.Id == id, ct), "Game not found.", 404);
        var images = await db.ProductImages.AsNoTracking().Where(x => x.ProductId == id)
            .OrderBy(x => x.SortOrder).Select(x => new { x.Id, x.ImageUrl, x.SortOrder }).ToListAsync(ct);
        return Ok(images);
    }

    [HttpPost("products/{id:guid}/images")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5_500_000)]
    public async Task<IActionResult> UploadImage(Guid id, IFormFile file,
        [FromForm] bool isCover, CancellationToken ct)
    {
        await Admin(ct);
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        AppValidation.Must(product is not null, "Game not found.", 404);
        AppValidation.Must(file is not null && file.Length is > 0 and <= 5_000_000,
            "Image must be between 1 byte and 5 MB.");
        var (extension, valid) = await ValidateImageAsync(file!, ct);
        AppValidation.Must(valid, "Only genuine PNG, JPEG or WebP images are allowed.");
        var filename = Guid.NewGuid().ToString("N") + extension;
        var targetDir = Path.Combine(hosting.WebRootPath, "uploads");
        Directory.CreateDirectory(targetDir);
        var full = Path.Combine(targetDir, filename);
        await using (var stream = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await file!.CopyToAsync(stream, ct);
        var url = "/uploads/" + filename;
        try
        {
            if (isCover) product!.CoverImageUrl = url;
            else
            {
                var highest = await db.ProductImages.Where(x => x.ProductId == id)
                    .MaxAsync(x => (int?)x.SortOrder, ct) ?? 0;
                db.ProductImages.Add(new ProductImage { ProductId = id, ImageUrl = url, SortOrder = highest + 1 });
            }
            await db.SaveChangesAsync(ct);
        }
        catch { System.IO.File.Delete(full); throw; }
        return Ok(new { imageUrl = url, isCover });
    }

    [HttpDelete("images/{id:guid}")]
    public async Task<IActionResult> DeleteGalleryImage(Guid id, CancellationToken ct)
    {
        await Admin(ct);
        var count = await db.ProductImages.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
        AppValidation.Must(count == 1, "Image not found.", 404);
        return NoContent();
    }

    private static async Task<(string Extension, bool IsValid)> ValidateImageAsync(IFormFile file, CancellationToken ct)
    {
        var signature = new byte[12];
        await using var source = file.OpenReadStream();
        var read = await source.ReadAsync(signature.AsMemory(), ct);
        if (read >= 8 && signature.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
            && file.ContentType == "image/png") return (".png", true);
        if (read >= 3 && signature[0] == 255 && signature[1] == 216 && signature[2] == 255
            && file.ContentType == "image/jpeg") return (".jpg", true);
        if (read == 12 && System.Text.Encoding.ASCII.GetString(signature, 0, 4) == "RIFF"
            && System.Text.Encoding.ASCII.GetString(signature, 8, 4) == "WEBP"
            && file.ContentType == "image/webp") return (".webp", true);
        return ("", false);
    }
}
