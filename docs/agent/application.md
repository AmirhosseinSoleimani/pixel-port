# Application Layer Guide for Agents

## Purpose and dependency direction

`PixelPort.Application` contains use-case orchestration, application contracts, validation, mapping, and persistence abstractions. It references Domain and EF Core abstractions needed to compose queries, but must not reference Infrastructure or API.

Infrastructure implements `IStoreDb` using the single EF Core DbContext. API is the composition root and calls Application services.

## Context-oriented structure

Keep application code grouped by business context. A context owns its request/response contracts and focused services:

```text
PixelPort.Application
├── Abstractions
│   └── Persistence
│       └── IStoreDb.cs
├── Common
│   ├── Errors
│   ├── Models
│   ├── Pricing
│   ├── Security
│   └── Validation
├── Users
│   ├── Contracts
│   └── Services
├── Products
│   ├── Contracts
│   └── Services
├── Carts
│   ├── Contracts
│   └── Services
├── Orders
│   ├── Contracts
│   └── Services
├── Payments
│   ├── Contracts
│   └── Services
└── Administration
    └── Contracts
```

Keep each request/response contract and service in its context. Do not put unrelated DTOs, use cases, or persistence abstractions into one root `Contracts.cs` or generic service file. A file should have one clear reason to change.

## Current use-case ownership

- Users: OTP start/verify, session validation/revocation, profile read/update.
- Products: public product search/detail, categories/tags, home sections, filter options, product and variant administration.
- Carts: get/add/update/remove cart items for the authenticated user.
- Orders: checkout, order listing/detail, cancellation.
- Payments: payment processing, idempotency, stock decrement, payment history.
- Administration: user listing, category management, dashboard aggregation.

## Domain is the source of truth

Application contracts and queries must use the current Domain model. Current core types include:

- `User`, `UserSession`, `OtpSession`, `Role`, `UserRole`
- `Product`, `ProductContent`, `ProductImage`, `ProductVariant`, `Category`, `ProductCategory`, `Tag`, `ProductTag`
- `Cart`, `CartItem`
- `Order`, `OrderItem`
- `Payment`

Do not reintroduce legacy concepts that are absent from Domain, including `ProductOffer`, `PaymentTransaction`, `ProductReview`, `GamePlatform`, or an enum-style `UserRole`. Platform, capacity, order status, payment status, and image type come from `PixelPort.Domain.Enums`.

The current Domain does not define product reviews/ratings. Do not expose fake review functionality or invent persistence for it in Application. Product content is stored in `ProductContent.ContentJson`; variants contain base price, discount amount, and stock. A cart item references a product variant. An order item stores a variant reference and price/platform/capacity snapshots.

## Persistence abstraction

`Abstractions/Persistence/IStoreDb.cs` is the Application-facing persistence contract. It exposes DbSets for the Domain entities and EF Core's `DatabaseFacade` for transactions. Infrastructure's `StoreDb` implements this contract. Do not create a second DbContext or an Infrastructure dependency in Application.

## Responsibilities and transaction boundaries

- Application services validate use-case input and coordinate persistence.
- Domain entities remain free of EF Core and HTTP concerns.
- Infrastructure owns provider-specific mapping, migrations, and PostgreSQL details.
- Payment stock decrement and payment/order state changes must occur in one database transaction. Lock the order row on PostgreSQL to make repeat payment requests idempotent.
- Preserve historical orders and payments. Product deletion should not cascade into purchased records.
- Authentication uses OTP sessions and persisted user sessions. Session validity must check expiry and revocation.
- The demo OTP is not production authentication; keep its use behind the explicit demo-auth configuration gate in API.

## API compatibility

The API controllers translate HTTP inputs to Application contracts and call the context services. They must not contain persistence queries or business workflows. When Application contracts change, update API controllers and agent docs in the same task branch.

## Verification

Run `dotnet build PixelPort.sln` and relevant tests when a .NET SDK is available. Integration tests require a dedicated disposable PostgreSQL database. Never report checks as passed unless they were actually executed.
