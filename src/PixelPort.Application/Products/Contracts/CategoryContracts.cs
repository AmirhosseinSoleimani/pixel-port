namespace PixelPort.Application.Products.Contracts;

public sealed record CategoryUpsertRequest(string Name, string Slug)
{
    public string Code => Slug;
}

public sealed record TagUpsertRequest(string Title, string Code, bool IsHomeSection, int SortOrder);
