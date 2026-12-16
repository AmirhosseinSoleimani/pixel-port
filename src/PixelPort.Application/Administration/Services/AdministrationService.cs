using Microsoft.EntityFrameworkCore;
using PixelPort.Application.Abstractions.Persistence;
using PixelPort.Application.Common.Errors;
using PixelPort.Application.Common.Models;
using PixelPort.Application.Common.Validation;
using PixelPort.Application.Users.Contracts;
using PixelPort.Application.Administration.Contracts;
using PixelPort.Application.Products.Contracts;
using PixelPort.Domain;
using PixelPort.Domain.Users;
using PixelPort.Domain.Products;

namespace PixelPort.Application.Administration.Services;

public sealed class AdministrationService(IStoreDb db)
{
    public async Task<PageResult<AdminUserDto>> UsersAsync(int page, int pageSize, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking().Include(x => x.UserRoles).ThenInclude(x => x.Role);
        var total = await query.CountAsync(ct);
        var p = AppValidation.Page(page);
        var size = AppValidation.PageSize(pageSize);
        var users = await query.OrderByDescending(x => x.CreatedAt).Skip((p - 1) * size).Take(size).ToListAsync(ct);
        return new(users.Select(x => new AdminUserDto(x.Id, x.PhoneNumber, x.FirstName, x.LastName, x.Email,
            x.UserRoles.Where(r => r.Role.IsActive).Select(r => r.Role.Code).ToArray(), x.CreatedAt)).ToArray(), p, size, total);
    }

    public async Task<CategoryDto> SaveCategoryAsync(Guid? id, string name, string code, CancellationToken ct)
    {
        name = name.Trim();
        code = code.Trim();
        AppValidation.Must(name.Length is >= 2 and <= 100 && code.Length is >= 2 and <= 100, "Invalid category name or code.");
        AppValidation.Must(!await db.Categories.AnyAsync(x => x.Code == code && (!id.HasValue || x.Id != id), ct), "Category code already exists.", 409);
        Category category;
        if (id.HasValue)
            category = await db.Categories.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new AppException(404, "Category not found.");
        else
        {
            category = new Category { Name = name, Code = code };
            db.Categories.Add(category);
        }
        category.Name = name;
        category.Code = code;
        await db.SaveChangesAsync(ct);
        return new(category.Id, category.Name, category.Code);
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct)
    {
        AppValidation.Must(!await db.ProductCategories.AnyAsync(x => x.CategoryId == id, ct), "Category is assigned to products.", 409);
        var category = await db.Categories.SingleOrDefaultAsync(x => x.Id == id, ct);
        AppValidation.Must(category is not null, "Category not found.", 404);
        db.Categories.Remove(category!);
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<TagDto>> TagsAsync(CancellationToken ct) =>
        await db.Tags.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Title)
            .Select(x => new TagDto(x.Id, x.Title, x.Code, x.IsHomeSection, x.SortOrder)).ToListAsync(ct);

    public async Task<TagDto> SaveTagAsync(Guid? id, TagUpsertRequest request, CancellationToken ct)
    {
        var title = request.Title.Trim();
        var code = request.Code.Trim().ToLowerInvariant();
        AppValidation.Must(title.Length is >= 2 and <= 100 && code.Length is >= 2 and <= 100,
            "Invalid tag title or code.");
        AppValidation.Must(!await db.Tags.AnyAsync(x => x.Code == code && (!id.HasValue || x.Id != id), ct),
            "Tag code already exists.", 409);

        Tag tag;
        if (id.HasValue)
            tag = await db.Tags.SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new AppException(404, "Tag not found.");
        else
        {
            tag = new Tag { Title = title, Code = code };
            db.Tags.Add(tag);
        }

        tag.Title = title;
        tag.Code = code;
        tag.IsHomeSection = request.IsHomeSection;
        tag.SortOrder = request.SortOrder;
        tag.IsActive = true;
        await db.SaveChangesAsync(ct);
        return new(tag.Id, tag.Title, tag.Code, tag.IsHomeSection, tag.SortOrder);
    }

    public async Task DeleteTagAsync(Guid id, CancellationToken ct)
    {
        var tag = await db.Tags.SingleOrDefaultAsync(x => x.Id == id, ct);
        AppValidation.Must(tag is not null, "Tag not found.", 404);
        tag!.IsActive = false;
        tag.IsHomeSection = false;
        await db.SaveChangesAsync(ct);
    }

    public async Task<AdminDashboardDto> DashboardAsync(CancellationToken ct)
    {
        var users = await db.Users.CountAsync(ct);
        var products = await db.Products.CountAsync(ct);
        var paidPayments = await db.Payments.Where(x => x.Status == PixelPort.Domain.Enums.PaymentStatus.Succeeded).ToListAsync(ct);
        var successfulOrders = await db.Orders.CountAsync(x => x.Status == PixelPort.Domain.Enums.OrderStatus.Completed, ct);
        var sold = await db.OrderItems.Where(x => x.Order.Status == PixelPort.Domain.Enums.OrderStatus.Completed)
            .SumAsync(x => (int?)x.Quantity, ct) ?? 0;
        var lowStock = await db.ProductVariants.CountAsync(x => x.StockQuantity <= 2, ct);
        return new(users, products, successfulOrders, paidPayments.Sum(x => x.Amount), paidPayments.Count, sold,
            lowStock, [], []);
    }
}
