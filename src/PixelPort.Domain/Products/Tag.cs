namespace PixelPort.Domain.Products;

public sealed class Tag
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Title { get; set; }
    public required string Code { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsHomeSection { get; set; }
    public int SortOrder { get; set; }
    public List<ProductTag> ProductTags { get; set; } = [];
}
