using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PixelPort.Application;
using PixelPort.Domain;

namespace PixelPort.Infrastructure.Persistence;

public static class DemoSeed
{
    private sealed record Game(string Title, string Slug, DateOnly Date, string Platforms, string Genres, string Description);
    private static readonly Game[] Games =
    [
        new("God of War Ragnarök", "god-of-war-ragnarok", new DateOnly(2022, 11, 9), "45", "Action,Adventure", "A mythic action adventure across the Nine Realms."),
        new("Horizon Forbidden West", "horizon-forbidden-west", new DateOnly(2022, 2, 18), "45", "Action,Open World", "Explore an enormous machine-filled frontier."),
        new("Marvel's Spider-Man 2", "marvels-spider-man-2", new DateOnly(2023, 10, 20), "5", "Action,Open World", "Swing through an expanded Marvel's New York."),
        new("Marvel's Spider-Man: Miles Morales", "spider-man-miles-morales", new DateOnly(2020, 11, 12), "45", "Action,Adventure", "A new Spider-Man discovers his own powers."),
        new("Astro Bot", "astro-bot", new DateOnly(2024, 9, 6), "5", "Platformer,Adventure", "A colorful cosmic platforming journey."),
        new("Gran Turismo 7", "gran-turismo-7", new DateOnly(2022, 3, 4), "45", "Racing,Sports", "Race, tune and collect an incredible car lineup."),
        new("Demon's Souls", "demons-souls", new DateOnly(2020, 11, 12), "5", "Action,RPG", "Conquer a legendary dark fantasy challenge."),
        new("Ratchet & Clank: Rift Apart", "ratchet-and-clank-rift-apart", new DateOnly(2021, 6, 11), "5", "Action,Platformer", "Jump between dimensions in a sci-fi adventure."),
        new("Returnal", "returnal", new DateOnly(2021, 4, 30), "5", "Action,Shooter", "Break the cycle on a mysterious alien planet."),
        new("Ghost of Tsushima Director's Cut", "ghost-of-tsushima-directors-cut", new DateOnly(2021, 8, 20), "45", "Action,Open World", "Become a samurai and explore feudal Japan."),
        new("The Last of Us Part I", "the-last-of-us-part-1", new DateOnly(2022, 9, 2), "5", "Action,Adventure", "Survive a powerful post-apocalyptic story."),
        new("The Last of Us Part II Remastered", "the-last-of-us-part-2-remastered", new DateOnly(2024, 1, 19), "5", "Action,Adventure", "An acclaimed survival drama revisited for PS5."),
        new("Helldivers 2", "helldivers-2", new DateOnly(2024, 2, 8), "5", "Shooter,Action", "Cooperate to defend Super Earth."),
        new("Stellar Blade", "stellar-blade", new DateOnly(2024, 4, 26), "5", "Action,RPG", "Battle through a stylized sci-fi world."),
        new("Final Fantasy XVI", "final-fantasy-16", new DateOnly(2023, 6, 22), "5", "RPG,Action", "Epic fantasy action and political intrigue."),
        new("Final Fantasy VII Rebirth", "final-fantasy-7-rebirth", new DateOnly(2024, 2, 29), "5", "RPG,Adventure", "Continue a sweeping reimagined adventure."),
        new("Final Fantasy VII Remake Intergrade", "final-fantasy-7-remake-intergrade", new DateOnly(2021, 6, 10), "5", "RPG,Action", "Return to Midgar in an enhanced edition."),
        new("Elden Ring", "elden-ring", new DateOnly(2022, 2, 25), "45", "RPG,Open World", "Traverse the sprawling Lands Between."),
        new("Armored Core VI: Fires of Rubicon", "armored-core-6", new DateOnly(2023, 8, 25), "45", "Action,Shooter", "Customize a mech for intense combat missions."),
        new("Sekiro: Shadows Die Twice", "sekiro-shadows-die-twice", new DateOnly(2019, 3, 22), "4", "Action,Adventure", "Master precision combat in Sengoku Japan."),
        new("Dark Souls III", "dark-souls-3", new DateOnly(2016, 4, 12), "4", "RPG,Action", "Face towering challenges in a haunting world."),
        new("Resident Evil 4", "resident-evil-4-remake", new DateOnly(2023, 3, 24), "45", "Horror,Action", "Fight to survive in a reimagined horror classic."),
        new("Resident Evil Village", "resident-evil-village", new DateOnly(2021, 5, 7), "45", "Horror,Action", "Explore a sinister village full of secrets."),
        new("Resident Evil 2", "resident-evil-2-remake", new DateOnly(2019, 1, 25), "45", "Horror,Adventure", "Escape Raccoon City in a survival horror remake."),
        new("Silent Hill 2", "silent-hill-2-remake", new DateOnly(2024, 10, 8), "5", "Horror,Adventure", "Explore a haunting town filled with mystery."),
        new("Dead Space", "dead-space-remake", new DateOnly(2023, 1, 27), "5", "Horror,Shooter", "Survive a terrifying sci-fi nightmare."),
        new("Alan Wake 2", "alan-wake-2", new DateOnly(2023, 10, 27), "5", "Horror,Adventure", "Unravel an eerie supernatural story."),
        new("Hogwarts Legacy", "hogwarts-legacy", new DateOnly(2023, 2, 10), "45", "RPG,Open World", "Discover a spellbinding open-world school."),
        new("Cyberpunk 2077", "cyberpunk-2077", new DateOnly(2020, 12, 10), "45", "RPG,Open World", "Find your story in Night City."),
        new("The Witcher 3: Wild Hunt", "the-witcher-3-wild-hunt", new DateOnly(2015, 5, 19), "45", "RPG,Open World", "Follow Geralt through a rich fantasy world."),
        new("Assassin's Creed Mirage", "assassins-creed-mirage", new DateOnly(2023, 10, 5), "45", "Action,Adventure", "Become a master assassin in historic Baghdad."),
        new("Assassin's Creed Valhalla", "assassins-creed-valhalla", new DateOnly(2020, 11, 10), "45", "Action,Open World", "Lead a Viking saga across England."),
        new("Far Cry 6", "far-cry-6", new DateOnly(2021, 10, 7), "45", "Shooter,Open World", "Fight to liberate a Caribbean island."),
        new("Red Dead Redemption 2", "red-dead-redemption-2", new DateOnly(2018, 10, 26), "4", "Action,Open World", "Live an immersive outlaw story in the American West."),
        new("Grand Theft Auto V (PS5)", "grand-theft-auto-5-ps5", new DateOnly(2022, 3, 15), "5", "Action,Open World", "Explore Los Santos in the PS5 edition."),
        new("It Takes Two", "it-takes-two", new DateOnly(2021, 3, 26), "45", "Adventure,Platformer", "A cooperative adventure made for two."),
        new("A Way Out", "a-way-out", new DateOnly(2018, 3, 23), "4", "Adventure,Action", "Escape together in a cooperative story."),
        new("Stray", "stray", new DateOnly(2022, 7, 19), "45", "Adventure,Indie", "Explore a cybercity through a cat's eyes."),
        new("Kena: Bridge of Spirits", "kena-bridge-of-spirits", new DateOnly(2021, 9, 21), "45", "Adventure,Action", "Restore balance in a beautiful spirit world."),
        new("Hades", "hades", new DateOnly(2021, 8, 13), "45", "Action,Indie", "Fight your way out of the Underworld."),
        new("Sifu", "sifu", new DateOnly(2022, 2, 8), "45", "Action,Fighting", "Master kung fu through challenging encounters."),
        new("Street Fighter 6", "street-fighter-6", new DateOnly(2023, 6, 2), "45", "Fighting,Sports", "Build your skill in a new generation of fighting."),
        new("Tekken 8", "tekken-8", new DateOnly(2024, 1, 26), "5", "Fighting,Action", "Step into iconic 3D fighting battles."),
        new("Mortal Kombat 1", "mortal-kombat-1", new DateOnly(2023, 9, 19), "5", "Fighting,Action", "A reinvented fighting universe."),
        new("EA Sports FC 24", "ea-sports-fc-24", new DateOnly(2023, 9, 29), "45", "Sports", "Take to the pitch in a football simulation."),
        new("NBA 2K24", "nba-2k24", new DateOnly(2023, 9, 8), "45", "Sports", "Compete on the basketball court."),
        new("F1 24", "f1-24", new DateOnly(2024, 5, 31), "45", "Racing,Sports", "Race in the official Formula 1 championship."),
        new("Need for Speed Unbound", "need-for-speed-unbound", new DateOnly(2022, 12, 2), "5", "Racing", "Express yourself in street-racing competition."),
        new("The Crew Motorfest", "the-crew-motorfest", new DateOnly(2023, 9, 14), "45", "Racing,Open World", "Explore a festival of open-world motorsport."),
        new("Ghost of Yōtei", "ghost-of-yotei", new DateOnly(2025, 10, 2), "5", "Action,Open World", "Embark on a new adventure set in northern Japan."),
    ];

    private static Guid StableId(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("PixelPort-Demo-v1:" + key));
        var bytes = hash.Take(16).ToArray();
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x40);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }

    public static async Task SeedAsync(IStoreDb db, string? adminPhone, CancellationToken ct = default)
    {
        string[] names = ["Action", "Adventure", "Racing", "Sports", "RPG", "Horror",
            "Open World", "Fighting", "Shooter", "Platformer", "Indie"];
        // A successful catalog seed inserts all 50 games in a single SaveChanges transaction.
        // Once that marker exists, never resurrect administrator-deleted categories or titles.
        var catalogAlreadySeeded = await db.Products.AsNoTracking()
            .AnyAsync(p => p.Id == StableId("game:" + Games[0].Slug), ct);
        var existing = catalogAlreadySeeded ? new List<Guid>() :
            await db.Categories.AsNoTracking().Select(c => c.Id).ToListAsync(ct);
        var categoryLookup = new Dictionary<string, Guid>(StringComparer.Ordinal);
        if (!catalogAlreadySeeded) foreach (var name in names)
        {
            var slug = name.ToLowerInvariant().Replace(' ', '-');
            var id = StableId("genre:" + slug);
            categoryLookup[name] = id;
            if (!existing.Contains(id)) db.Categories.Add(new Category { Id = id, Name = name, Slug = slug });
        }
        await db.SaveChangesAsync(ct);

        var ids = catalogAlreadySeeded ? new List<Guid>() :
            await db.Products.AsNoTracking().Select(p => p.Id).ToListAsync(ct);
        for (var i = 0; !catalogAlreadySeeded && i < Games.Length; i++)
        {
            var g = Games[i];
            var id = StableId("game:" + g.Slug);
            if (ids.Contains(id)) continue; // Preserve any administrator edits on subsequent startups.
            var createdAt = DateTimeOffset.Parse("2026-11-01T00:00:00+00:00").AddDays(-i);
            var product = new Product
            {
                Id = id, Title = g.Title, Slug = g.Slug, ShortDescription = g.Description,
                ContentHtml = $"<h2>About {System.Net.WebUtility.HtmlEncode(g.Title)}</h2><p>{System.Net.WebUtility.HtmlEncode(g.Description)}</p>",
                CoverImageUrl = "/covers/" + g.Slug + ".svg", ReleaseDate = g.Date,
                IsPublished = true, IsFeatured = i % 7 == 0 || i == 49,
                CreatedAt = createdAt, UpdatedAt = createdAt, PublishedAt = createdAt
            };
            foreach (var genre in g.Genres.Split(','))
                product.ProductCategories.Add(new ProductCategory { ProductId = id, CategoryId = categoryLookup[genre] });
            foreach (var platform in g.Platforms)
            {
                var gamePlatform = platform == '4' ? GamePlatform.PS4 : GamePlatform.PS5;
                foreach (var capacity in new[] { 2, 3 })
                {
                    var price = 1_200_000m + (i % 11) * 225_000m + (platform == '5' ? 300_000m : 0m)
                        + (capacity == 3 ? -250_000m : 0m);
                    var discount = (i + capacity) % 7 == 0 ? 35m : (i + capacity) % 3 == 0 ? 20m : 0m;
                    product.Offers.Add(new ProductOffer
                    {
                        ProductId = id, Platform = gamePlatform, Capacity = capacity,
                        BasePrice = price, DiscountPercent = discount,
                        StockQuantity = (i + capacity + (platform == '5' ? 1 : 0)) % 6, IsActive = true
                    });
                }
            }
            db.Products.Add(product);
        }
        await db.SaveChangesAsync(ct);

        // Fictional local-demo users. None of their profiles or purchases are invented.
        if (!catalogAlreadySeeded) foreach (var phone in new[] { "+989000000020", "+989000000021", "+989000000022" })
        {
            if (!await db.Users.AnyAsync(u => u.PhoneNumber == phone, ct))
                db.Users.Add(new User { PhoneNumber = phone, Role = UserRole.Customer });
        }
        if (!string.IsNullOrWhiteSpace(adminPhone))
        {
            AppValidation.Must(Regex.IsMatch(adminPhone, @"^\+?[0-9]{8,15}$"), "Demo admin phone must be a valid international phone number.");
            var admin = await db.Users.FirstOrDefaultAsync(u => u.PhoneNumber == adminPhone, ct);
            if (admin is null) db.Users.Add(new User { PhoneNumber = adminPhone, Role = UserRole.Admin });
            else admin.Role = UserRole.Admin; // Explicitly configured DEMO admin, not an API-supplied role.
        }
        await db.SaveChangesAsync(ct);
    }
}
