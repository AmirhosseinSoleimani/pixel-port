# PixelPort Architecture Guide for Agents

## Solution shape

PixelPort is a .NET 8 solution organized into these application layers:

- `PixelPort.Domain`: business entities and enums.
- `PixelPort.Application`: application services, contracts, DTOs, and use cases.
- `PixelPort.Infrastructure`: EF Core persistence, PostgreSQL provider configuration, entity mappings, and migrations.
- `PixelPort.Api`: HTTP controllers, composition root, static web assets, and hosting.

Keep dependencies pointing inward. Domain must not depend on EF Core, Npgsql, API, or Infrastructure. Infrastructure may reference Domain and the contracts it implements. Provider-specific persistence details belong in Infrastructure.

## Infrastructure structure

Use one DbContext for the store and one configuration file per persisted entity. Group configuration files by the same business areas used by Domain:

```text
PixelPort.Infrastructure
├── DependencyInjection.cs
└── Persistence
    ├── StoreDb.cs
    ├── Configurations
    │   ├── Users
    │   ├── Products
    │   ├── Carts
    │   ├── Orders
    │   └── Payments
    └── Migrations
```

Each configuration implements `IEntityTypeConfiguration<TEntity>`. Discover configurations using `ApplyConfigurationsFromAssembly(typeof(StoreDb).Assembly)`; do not manually configure the same entity twice in the DbContext.

## Persisted entities and DbSets

The DbContext contains one DbSet for each persisted Domain entity:

### Users

- `User`
- `UserSession`
- `OtpSession`
- `Role`
- `UserRole`

### Products

- `Product`
- `ProductContent`
- `ProductImage`
- `ProductVariant`
- `Category`
- `ProductCategory`
- `Tag`
- `ProductTag`

### Carts

- `Cart`
- `CartItem`

### Orders

- `Order`
- `OrderItem`

### Payments

- `Payment`

Total: 18 persisted entity types and 18 DbSet properties.

## Domain namespace and mapping conventions

Use the namespace declared by the entity, and keep it aligned with its Domain folder and business area. Do not introduce singular/plural namespace variants for entities in the same aggregate.

- User entities are in `PixelPort.Domain.Users`.
- Cart entities (`Cart` and `CartItem`) are in `PixelPort.Domain.Carts`.
- Most catalog entities are in `PixelPort.Domain.Products`.
- `Category`, `ProductCategory`, and `ProductImage` are currently in `PixelPort.Domain`.
- Orders are in `PixelPort.Domain.Orders`.
- Payments are in `PixelPort.Domain.Payments`.

Import Cart entities with the ordinary directive `using PixelPort.Domain.Carts;`. Do not create a `CartItemEntity` alias: `CartItem` belongs to the same namespace as `Cart`. Likewise, use the normal `PixelPort.Domain.Users` import for `User` unless a real type-name collision is introduced.

Additional mapping considerations:

- `ProductVariant.Price`, `Order.TotlaAmount`, `OrderItem.UnitPrice`, and `OrderItem.TotalPrice` are computed members. Do not persist them as ordinary columns.
- `ProductContent.product` is the current navigation member name; preserve the Domain name unless a separate Domain change is requested.
- `Order.User` and `Order.Items` are fields rather than properties in the current Domain model. Configure field-backed navigations deliberately.
- `Payment.PaitAt` is the current Domain member spelling. If mapping it to a conventional database column name, explicitly map the column without silently renaming the Domain member.
- Enum values are persisted as integers unless a specific requirement states otherwise.
- Monetary values use explicit decimal precision suitable for PostgreSQL numeric columns.
- Define foreign-key delete behavior deliberately. Preserve order and payment history; avoid cascading deletes that can remove purchased records.

## DbContext and dependency registration

- Keep all 18 DbSet properties in the single store DbContext.
- Apply entity configurations from the Infrastructure assembly.
- Register the PostgreSQL DbContext through the Infrastructure dependency-registration extension.
- Read connection strings from application configuration; never hardcode credentials.
- Keep EF Core package versions aligned with the solution.

## Migrations

- Migrations and the model snapshot must represent the same model as the current DbContext and configurations.
- Never edit an already-applied migration to change deployed schema history. Add a new migration for subsequent schema changes.
- Review generated migration operations and SQL before committing.
- Do not delete seed logic or existing migration history unless explicitly required and documented.
- Report whether migration generation and database application were actually executed.


## Application layer

Application code is grouped by business context. See `docs/agent/application.md` for the detailed folder structure, use-case ownership, contracts, persistence abstraction, and rules for keeping Application aligned with Domain. Application references Domain; Infrastructure implements the Application persistence abstraction; API composes the services.
