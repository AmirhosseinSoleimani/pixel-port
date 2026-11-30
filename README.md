# PixelPort — PS4 & PS5 Digital Game Store MVP

A compact **ASP.NET Core 8 + EF Core 8 + PostgreSQL** storefront and administration panel. One API host serves both REST endpoints and a responsive, dependency-free HTML/CSS/JavaScript application. This is a **controlled demo**, not a ready-for-production service.

## Feature coverage

- Four projects/layers: Domain, Application (services, DTOs, rules, EF provider-independent `IStoreDb`), Infrastructure (Npgsql persistence, migrations and deterministic demo seed), API (controllers and static UI), plus xUnit tests.
- Phone OTP (`00000`, demo only), single-use 5-minute OTP sessions, basic request throttling, opaque `X-Session-Id` user sessions, explicit admin checks, session rotation and logout.
- Public home feed + seven dedicated endpoints: new releases, recently added, discounted, biggest discounts, top rated, best sellers, featured.
- 50 recognizable PS4/PS5 games, 11 categories, sample pricing/discounts/stock, independent PS4/PS5 + capacity 2/3 offers; capacity 4 and other values 1–10 can be added by admin.
- Server-side product search, combinable filters, sorting, pagination, review aggregation; rich descriptions and category relationships.
- Anonymous cart in browser storage, cart sync after login, authenticated DB cart; profile-gated checkout and two-second simulated payment.
- Atomic stock decrement inside PostgreSQL transaction and conditional `UPDATE`, row locking for payment idempotence, paid-order library and history.
- Product and category CRUD, cover/gallery uploads, inventory editing, moderation, user list, revenue dashboard and order/payment views.
- Mobile responsive interface served from `src/PixelPort.Api/wwwroot`, with no frontend build step.
- Optional GitHub Actions pipeline at `.github/workflows/ci.yml` to build .NET, run xUnit unit/integration tests with PostgreSQL, and check JavaScript syntax after uploading the source to a repository.

## Requirements

1. .NET SDK **8.x**
2. PostgreSQL 14+ (or another PostgreSQL version supported by your Npgsql provider)
3. An isolated development database named `pixelport` and a database user with migration permissions.

A **single Production deployment** is provided by `deploy.ps1` (Windows) and `deploy/remote-deploy.sh` (Ubuntu). No Docker, EF CLI on the server, or frontend build is needed. See `docs/DEPLOY_FA.md`.

## Quick start (Windows PowerShell)

In the project root, set the environment values for this PowerShell window (replace the database password):

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5010'
$env:ConnectionStrings__Default = 'Host=127.0.0.1;Port=5432;Database=pixelport;Username=postgres;Password=YOUR_LOCAL_PASSWORD'
$env:Demo__AdminPhone = '+989000000001'  # Fictional training number
$env:Demo__ExplicitlyAllowInsecureAuth = 'true'  # ONLY for a private, isolated local demo

dotnet restore PixelPort.sln
dotnet run --project src/PixelPort.Api
```

Open **http://127.0.0.1:5010**. API documentation is at **http://127.0.0.1:5010/swagger**.

If `pixelport` does not yet exist, create the database using pgAdmin or:

```sql
CREATE DATABASE pixelport;
```

EF Core migration `20261112000000_InitialCreate` is automatically applied on startup. The startup seed adds only missing demo products/categories/customers, and does **not** overwrite edits on existing seeded products. Changes to the schema are versioned with EF migrations and `StoreDbModelSnapshot`.

Linux/macOS: export the same environment values (use quotes around the semicolon-containing connection string) and run `dotnet run --project src/PixelPort.Api`.

### Try the demo

1. Browse the homepage and open any game. Select a PS4/PS5 capacity offer with stock and add it to the cart.
2. Open Cart and Checkout. When prompted, sign in with an arbitrary fictional training number, e.g. `+989000000030`.
3. The fixed code for **explicitly enabled isolated local demos only** is **`00000`**. It is not sent by SMS.
4. Enter first name, last name, and email, then checkout, create an order and click **Simulate successful payment**.
5. After the two-second demo gateway delay, see the purchase in My Library, Orders and Payments. Stock is reduced once only.
6. For admin, sign in using exactly the `Demo__AdminPhone` configured above (with OTP `00000`). The API determines role; the frontend never chooses a role. Open `#/admin`.
7. Create a product, upload a licensed cover/gallery, assign categories, add offers for capacity 2/3 or 4, set stock, prices, discounts and publish. Refresh the homepage to see the updated catalog.

**IMPORTANT:** Anyone able to use the fixed OTP with the seeded admin phone could become an administrator in this demo. Do not enable demo authentication for Internet-facing use or enter actual customer data into this demo. The host now starts and serves Swagger in its single Production environment, but the **demo OTP login endpoints return HTTP 503** unless `Demo:ExplicitlyAllowInsecureAuth=true` is deliberately configured. Never enable that override for a publicly accessible instance; use a real OTP/SMS implementation first. Use real OTP/SMS, session expiry, rate limiting per IP, proper identity/authorization, CSRF defenses where relevant, anti-XSS hardening, secure account storage and secret management before accepting real customers.

## Project structure

```text
PixelPort.sln
src/
  PixelPort.Domain/          Entities, enums, pricing business rules
  PixelPort.Application/     Application services, DTOs, validation, HTML allowlist
  PixelPort.Infrastructure/  DbContext, EF Core migration and model snapshot, seed data
  PixelPort.Api/             Controllers, startup, Swagger, responsive static SPA
    wwwroot/assets/         UI source and styles
    wwwroot/covers/         50 custom illustrative SVG placeholder covers
    wwwroot/uploads/        Runtime admin image uploads (git-ignored)
tests/PixelPort.Tests/      xUnit unit and opt-in PostgreSQL integration tests
scripts/                    Game fixture manifest and API smoke test
```

All requests to `/api/...` are handled by controllers. All other routes serve the SPA shell; client-side navigation uses hashes (`#/shop`, `#/game/{id}`, `#/admin`). No external frontend packages, CQRS, JWT, broker, Redis or microservices are required.

## Main API endpoints

| Area | Endpoints |
| --- | --- |
| Authentication | `POST /api/auth/otp/start`, `POST /api/auth/otp/verify`, `POST /api/auth/logout` |
| Profile | `GET/PUT /api/users/me` |
| Home | `GET /api/home` and seven `GET /api/home/{new-releases,recently-added,discounted,biggest-discounts,top-rated,best-sellers,featured}` endpoints |
| Catalog | `GET /api/categories`, `GET /api/products`, `GET /api/products/search`, `GET /api/products/filters`, `GET /api/products/{id}` |
| Reviews | `GET/POST /api/products/{id}/reviews`, `PUT/DELETE /api/products/{id}/reviews/me` |
| Cart | `GET /api/cart`, `POST /api/cart/items`, `PUT/DELETE /api/cart/items/{id}` |
| Checkout | `POST /api/checkout`, `POST /api/payments/simulate` |
| History | `GET /api/orders`, `GET /api/orders/{id}`, `POST /api/orders/{id}/cancel`, `GET /api/payments/history` |
| Library | `GET /api/library`, `GET /api/library/{orderItemId}` |
| Admin | `/api/admin/dashboard`, `/users`, `/products`, `/products/{id}`, `/products/{id}/images`, `/products/{id}/offers`, `/offers/{id}`, `/categories[/{id}]`, `/orders`, `/payments`, `/reviews[/{id}]` |

Pass `X-Session-Id: <uuid>` on each protected request. For query examples:

```http
GET /api/products?q=spider&platform=2&capacity=2&discountedOnly=true&inStockOnly=true&sort=price-asc&page=1&pageSize=12
GET /api/home/biggest-discounts?limit=8
GET /api/admin/orders?status=2&page=1&pageSize=20
```

Currency is configurable in `Pricing.Currency` (MVP uses **IRR**); server uses decimal precision `numeric(18,2)` and `AwayFromZero` rounding. Prices and inventory in seed data are **illustrative only**, not real-world market quotes. Product publication date is distinct from release date. The seed date is the date of the named PlayStation release/edition; later cross-platform upgrades may have different launch dates.

## Automated tests

Run offline unit tests once .NET/NuGet dependencies are restored:

```bash
dotnet test PixelPort.sln --filter 'Category!=Integration'
```

Integration tests **require a dedicated disposable PostgreSQL database**, set the following and opt in explicitly:

```powershell
$env:PIXELPORT_TEST_DATABASE = 'Host=127.0.0.1;Port=5432;Database=pixelport_tests;Username=postgres;Password=YOUR_LOCAL_PASSWORD'
dotnet test PixelPort.sln --filter 'Category=Integration'
```

Integration cases exercise single-use OTP, retry throttling, session rotation, role enforcement, checkout profile validation, repeat payment, concurrent purchase competition, no overselling, library, search, discounts, reviews, and rating calculations. They insert test-specific rows; use an isolated database.

For a quick end-to-end API check against a running server:

```bash
node scripts/smoke-test.mjs http://127.0.0.1:5010
```

## Security & intentional boundaries

- **The login OTP and user SessionId design is demo-only.** In particular, SessionId is stored in the Users table, is not time-limited, and browser storage is vulnerable if XSS occurs.
- PSN credential/TOTP delivery and automatic account allocation are **not implemented**. The Library displays a clear “not configured” message. Never expose credential secrets in product API responses.
- All uploaded images are locally stored and validated by size, content type and file signature, limited to PNG/JPEG/WebP. The basic built-in rich-text allowlist retains only a small tag set and safe image URLs; replace with a battle-tested sanitizer before accepting arbitrary untrusted HTML in production.
- All catalog images are **originally drawn SVG placeholders**, not official covers. Replace them only with assets you have permission to use.
- Concurrent inventory updates are guarded by a conditional SQL update in a transaction. Paid orders have price snapshots. The demo provider always returns a success outcome when inventory is available; there is no external payment gateway.
- There is no shipping, physical product fulfillment, real SMS, analytics tracker, refund workflow, real secrets store or production hosting/deployment automation.

## Verification note

A detailed verification record, including desktop/mobile browser previews using **mock API data**, is available in `docs/QA.md`.

This source package was authored in an environment **without the .NET SDK, a reachable NuGet feed, or a PostgreSQL daemon**. Its backend has not been compiled or executed here. JavaScript syntax and repository/static integrity have been checked; unit and database integration tests are included to execute in a real .NET/PostgreSQL setup. A GitHub Actions workflow is supplied for automated verification, but its status has **not** been observed in this environment. Treat the app as an implementation candidate pending that verification, not as a certified production-ready build.

## Release/platform source notes

The catalog fixture contains recognizable PlayStation games, with selected first-party release/platform information cross-checked against Sony's published release history and the PlayStation game catalog. Metadata should be reviewed again before commercial use.

- Sony Investor Relations: https://www.sony.com/en/SonyInfo/IR/library/er/pdf/26q2_supplement.pdf
- PlayStation PS4 titles: https://www.playstation.com/en-se/ps4/ps4-games/
- PlayStation game support: https://www.playstation.com/en-us/support/games/
