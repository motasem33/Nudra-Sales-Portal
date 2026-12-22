# Nudra Sales Portal

A bilingual (Arabic / English) inventory, sales and price-quote portal built for a
POS-hardware company: sales staff browse the live catalogue, record sales and
generate branded price-quote PDFs, while admins manage products, stock,
pricing rules and quotes from a protected panel.

> **Demo note:** this repository ships with generic demo seed products only.
> No real catalogue, pricing, customer or credential data is included.
> Production secrets are supplied through environment variables, never committed.

## Stack

- **Backend:** ASP.NET Core 8 Web API, layered architecture
  (Domain / Application / Infrastructure / Api), EF Core + SQL Server,
  JWT auth with BCrypt password hashing
- **Frontend:** React 18 + TypeScript + Vite, served by the API as a SPA
- **PDF:** server-side quote generation (Arabic RTL + English) with embedded
  Arabic fonts
- **Tests:** xUnit (pricing rules + Excel/CSV import round-trip)

## Features

- Sales catalogue: search, category/brand filters, sale (عروض) filter,
  pinned items, live stock quantities across multiple locations
- Record a sale with stock deduction and minimum-price floor enforcement
  (tax 16%, discount capped at 10%, never below the minimum price)
- Price quotes: build a quote from catalogue items and download a branded
  PDF in Arabic or English
- Custom / external quote builder: quote any external product with spec
  bullets and images, exported to the same proposal PDF template
- Admin panel: product CRUD with image upload, hide/pin/sale flags,
  Excel import/export, quote history, audit log, store-sync review
- Full Arabic UI translation with RTL layout (product names stay as entered)
- Read-only sync from an external store API (name/price/image/specs only —
  never overwrites local stock, pricing rules or manually uploaded images)
- First-run admin setup that closes permanently once the owner account exists

## Project layout

```
src/
  Nudra.Domain/          Entities + pricing rules (pure, unit-tested)
  Nudra.Application/     Services, DTOs, interfaces
  Nudra.Infrastructure/  EF Core DbContext, repositories, Excel, security, store sync
  Nudra.Api/             Controllers, Program.cs, quote PDF service, demo seed
  nudra-client/          React + TypeScript frontend
db/01_schema.sql         SQL Server schema (EF migrations also included)
tests/                   xUnit tests
```

## Getting started

Prerequisites: .NET 8 SDK, Node.js 18+, SQL Server (or LocalDB).

1. **Configure secrets** — copy `src/Nudra.Api/appsettings.example.json` values
   into environment variables (recommended) or user-secrets:

   ```
   ConnectionStrings__Default = Server=localhost;Database=NudraSales;Trusted_Connection=True;TrustServerCertificate=True
   Jwt__Key = <32+ random characters>
   ```

   The committed `appsettings.json` intentionally contains empty secret values.

2. **Build the frontend** (output is served by the API):

   ```
   cd src/nudra-client
   npm install
   npm run build
   ```

3. **Run the API** (creates tables and seeds demo products on first run):

   ```
   dotnet run --project src/Nudra.Api
   ```

4. Open the site, complete the one-time admin setup, and sign in to `/admin`.

Optional: point `StoreSync__BaseUrl` at a compatible store API to enable the
read-only catalogue sync; leave the placeholder to run standalone.

## Tests

```
dotnet test
```

## Author

Built by [Motasem Ramadan](https://github.com/motasem33) —
Backend / Full-Stack .NET Developer.
