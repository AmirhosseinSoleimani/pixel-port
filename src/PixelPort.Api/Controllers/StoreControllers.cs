using Microsoft.AspNetCore.Mvc;
using PixelPort.Application;
using PixelPort.Application.Administration.Services;
using PixelPort.Application.Carts.Contracts;
using PixelPort.Application.Carts.Services;
using PixelPort.Application.Orders.Contracts;
using PixelPort.Application.Orders.Services;
using PixelPort.Application.Payments.Contracts;
using PixelPort.Application.Payments.Services;
using PixelPort.Application.Products.Contracts;
using PixelPort.Application.Products.Services;
using PixelPort.Application.Users.Contracts;
using PixelPort.Application.Users.Services;
using PixelPort.Domain.Users;

namespace PixelPort.Api.Controllers;

[ApiController]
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

[Route("api/auth")]
public sealed class AuthController(AuthService auth, IConfiguration configuration) : StoreControllerBase(auth)
{
    private void EnsureDemoAuth() => PixelPort.Application.Common.Validation.AppValidation.Must(
        configuration.GetValue<bool>("Demo:ExplicitlyAllowInsecureAuth"),
        "Demo OTP login is disabled. Configure a real OTP provider before enabling authentication.", 503);

    [HttpPost("otp/start")]
    public Task<OtpStartResponse> Start(OtpStartRequest request, CancellationToken ct)
    { EnsureDemoAuth(); return auth.StartAsync(request, ct); }

    [HttpPost("otp/verify")]
    public Task<LoginResponse> Verify(OtpVerifyRequest request, CancellationToken ct)
    { EnsureDemoAuth(); return auth.VerifyAsync(request, ct); }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    { await auth.LogoutAsync(await Customer(ct), ct); return NoContent(); }
}

[Route("api/users")]
public sealed class UsersController(AuthService auth) : StoreControllerBase(auth)
{
    [HttpGet("me")]
    public async Task<UserDto> Me(CancellationToken ct) => UserMapping.ToDto(await Customer(ct));

    [HttpPut("me")]
    public async Task<UserDto> Update(UpdateProfileRequest request, CancellationToken ct) =>
        await auth.UpdateProfileAsync(await Customer(ct), request, ct);
}

[Route("api/products")]
public sealed class ProductsController(AuthService auth, CatalogService catalog) : StoreControllerBase(auth)
{
    [HttpGet]
    public Task<PixelPort.Application.Common.Models.PageResult<ProductCardDto>> List([FromQuery] ProductQuery query, CancellationToken ct) => catalog.SearchAsync(query, ct);
    [HttpGet("filters")]
    public Task<FilterOptionsDto> Filters(CancellationToken ct) => catalog.OptionsAsync(ct);
    [HttpGet("{id:guid}")]
    public Task<ProductDetailDto> Detail(Guid id, CancellationToken ct) => catalog.DetailAsync(id, false, ct);
}

[Route("api/categories")]
public sealed class CategoriesController(AuthService auth, CatalogService catalog) : StoreControllerBase(auth)
{
    [HttpGet]
    public Task<List<CategoryDto>> List(CancellationToken ct) => catalog.CategoriesAsync(ct);
}

[Route("api/home")]
public sealed class HomeController(AuthService auth, CatalogService catalog) : StoreControllerBase(auth)
{
    [HttpGet]
    public Task<HomeDto> Home([FromQuery] int limit = 12, CancellationToken ct = default) => catalog.HomeAsync(limit, ct);
}

[Route("api/cart")]
public sealed class CartController(AuthService auth, CartService carts) : StoreControllerBase(auth)
{
    [HttpGet]
    public async Task<CartDto> Get(CancellationToken ct) => await carts.GetAsync(await Customer(ct), ct);
    [HttpPost("items")]
    public async Task<CartDto> Add(AddCartItemRequest request, CancellationToken ct) => await carts.AddAsync(await Customer(ct), request, ct);
    [HttpPut("items/{id:guid}")]
    public async Task<CartDto> Update(Guid id, UpdateCartItemRequest request, CancellationToken ct) => await carts.UpdateAsync(await Customer(ct), id, request, ct);
    [HttpDelete("items/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await carts.RemoveAsync(await Customer(ct), id, ct); return NoContent(); }
}

[Route("api/checkout")]
public sealed class CheckoutController(AuthService auth, OrderService orders) : StoreControllerBase(auth)
{
    [HttpPost]
    public async Task<OrderDto> Checkout(CancellationToken ct) => await orders.CheckoutAsync(await Customer(ct), ct);
}

[Route("api/orders")]
public sealed class OrdersController(AuthService auth, OrderService orders) : StoreControllerBase(auth)
{
    [HttpGet]
    public async Task<PixelPort.Application.Common.Models.PageResult<OrderDto>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default) =>
        await orders.ListAsync(await Customer(ct), false, page, pageSize, ct);
    [HttpGet("{id:guid}")]
    public async Task<OrderDto> Get(Guid id, CancellationToken ct) => await orders.GetAsync(await Customer(ct), id, ct);
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) { await orders.CancelAsync(await Customer(ct), id, ct); return NoContent(); }
}

[Route("api/payments")]
public sealed class PaymentsController(AuthService auth, PaymentService payments) : StoreControllerBase(auth)
{
    [HttpPost("simulate")]
    public async Task<PaymentResultDto> Simulate(SimulatePaymentRequest request, CancellationToken ct) =>
        await payments.SimulateAsync(await Customer(ct), request.OrderId, ct);
    [HttpGet("history")]
    public async Task<PixelPort.Application.Common.Models.PageResult<PaymentDto>> History([FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default) =>
        await payments.HistoryAsync(await Customer(ct), false, page, pageSize, ct);
}

[Route("api/admin")]
public sealed class AdminController(AuthService auth, CatalogService catalog, ProductManagementService products,
    AdministrationService administration, OrderService orders, PaymentService payments) : StoreControllerBase(auth)
{
    [HttpGet("dashboard")]
    public async Task<PixelPort.Application.Administration.Contracts.AdminDashboardDto> Dashboard(CancellationToken ct)
    { await Admin(ct); return await administration.DashboardAsync(ct); }

    [HttpGet("users")]
    public async Task<PixelPort.Application.Common.Models.PageResult<AdminUserDto>> Users([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    { await Admin(ct); return await administration.UsersAsync(page, pageSize, ct); }

    [HttpGet("products")]
    public async Task<PixelPort.Application.Common.Models.PageResult<ProductCardDto>> Products([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    { await Admin(ct); return await catalog.SearchAsync(new ProductQuery { IncludeUnpublished = true, Page = page, PageSize = pageSize }, ct); }

    [HttpGet("products/{id:guid}")]
    public async Task<ProductDetailDto> Product(Guid id, CancellationToken ct)
    { await Admin(ct); return await catalog.DetailAsync(id, true, ct); }

    [HttpPost("products")]
    public async Task<ProductDetailDto> Create(ProductUpsertRequest request, CancellationToken ct)
    { await Admin(ct); return await products.SaveAsync(null, request, ct); }

    [HttpPut("products/{id:guid}")]
    public async Task<ProductDetailDto> Update(Guid id, ProductUpsertRequest request, CancellationToken ct)
    { await Admin(ct); return await products.SaveAsync(id, request, ct); }

    [HttpDelete("products/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    { await Admin(ct); await products.DeleteAsync(id, ct); return NoContent(); }

    [HttpPost("products/{id:guid}/variants")]
    public async Task<ProductVariantDto> AddVariant(Guid id, ProductVariantUpsertRequest request, CancellationToken ct)
    { await Admin(ct); return await products.SaveVariantAsync(id, null, request, ct); }

    [HttpPut("products/{productId:guid}/variants/{variantId:guid}")]
    public async Task<ProductVariantDto> UpdateVariant(Guid productId, Guid variantId, ProductVariantUpsertRequest request, CancellationToken ct)
    { await Admin(ct); return await products.SaveVariantAsync(productId, variantId, request, ct); }

    [HttpGet("orders")]
    public async Task<PixelPort.Application.Common.Models.PageResult<OrderDto>> Orders([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    { var user = await Admin(ct); return await orders.ListAsync(user, true, page, pageSize, ct); }

    [HttpGet("payments")]
    public async Task<PixelPort.Application.Common.Models.PageResult<PaymentDto>> Payments([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    { var user = await Admin(ct); return await payments.HistoryAsync(user, true, page, pageSize, ct); }

    [HttpPost("categories")]
    public async Task<CategoryDto> AddCategory(CategoryUpsertRequest request, CancellationToken ct)
    { await Admin(ct); return await administration.SaveCategoryAsync(null, request.Name, request.Code, ct); }

    [HttpPut("categories/{id:guid}")]
    public async Task<CategoryDto> UpdateCategory(Guid id, CategoryUpsertRequest request, CancellationToken ct)
    { await Admin(ct); return await administration.SaveCategoryAsync(id, request.Name, request.Code, ct); }

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    { await Admin(ct); await administration.DeleteCategoryAsync(id, ct); return NoContent(); }
}
