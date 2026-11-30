# Verification and handoff

## Checks performed while authoring

- `node --check src/PixelPort.Api/wwwroot/assets/app.js`: PASS
- `node --check scripts/smoke-test.mjs`: PASS
- HTML and XML parsing of the generated assets and project files: PASS
- 50 seeded game entries and 50 matching original placeholder SVG covers: PASS
- Browser smoke preview using local mocked **API fixture data**, not a live backend:
  - Homepage: seven discovery sections rendered, no JavaScript page exceptions
  - Shop routing and responsive layout: rendered at 1440px and 390px
  - Admin dashboard routing: rendered with a mocked administrator account
  - Mobile navigation: open/close state and `aria-expanded` functional
  - No horizontal document overflow at the checked desktop/mobile widths
  - The hero on narrow screens was adjusted to prevent decorative artwork overlapping CTA text

## Not verified here

- .NET solution compilation, NuGet restore, EF migrations and PostgreSQL execution
- xUnit unit/integration suite against live PostgreSQL
- Real end-to-end HTTP flows and simulated payment against a running .NET server
- Screenshot comparison at further device sizes, production security and load testing

The execution environment did not provide the .NET SDK or a PostgreSQL server. Run the commands in the root `README.md` on a .NET 8 development machine and review the GitHub Actions CI result before calling the demo stable.

## Reproduction plan

```bash
dotnet restore PixelPort.sln
dotnet build PixelPort.sln --no-restore
dotnet test PixelPort.sln --filter 'Category!=Integration'
# Set PIXELPORT_TEST_DATABASE to a dedicated PostgreSQL test DB first:
dotnet test PixelPort.sln --filter 'Category=Integration'
# Start PixelPort.Api with a development ConnectionStrings__Default:
node scripts/smoke-test.mjs http://127.0.0.1:5080
```

All visual previews in this report use **synthetic fixtures** solely to verify rendering, not actual persisted database records or backend API responses.
