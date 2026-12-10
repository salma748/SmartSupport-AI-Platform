# Bayt El-Ateeq (بيت العتيق) - online store for antiques and wooden frames

An e-commerce store (ASP.NET Core MVC, EF Core / SQL Server) with a **SmartSupport AI** module built in:
customers shop in a beige-and-brown storefront, pay cash on delivery, track every order on a timeline, and talk to a
Gemini-powered assistant (with human hand-off, tickets and refunds) from a chat bubble on every page.
The UI is English; all the shop data (products, customers, addresses, cities) is Arabic / Egyptian.

**Store features:** home page, collections, search / sort / paging, product page, session cart, checkout with Egyptian
governorates (delivery 40 / 55 / 70 EGP, free from 3000), "My orders", order tracking (5-step progress bar + event
history), tracking one of your orders by order number (signed-in customers), cancel an order, admin back office (move an order to the
next step, edit price / stock), and the chat API `/api/store-chat`. See `docs/ECOMMERCE_REPORT.md` for the details.

Underneath is the SmartSupport platform: Identity cookie auth + JSON API + a Gemini-powered AI agent with human hand-off.

```
SmartSupport-AI.slnx
src/SmartSupport-AI.DAL    EF Core, Identity, entities, repositories, migrations
src/SmartSupport-AI.BLL    services + DTOs (store, auth, conversations, tickets, orders/refunds, knowledge base, AI agent)
src/SmartSupport-AI.PL     web host: Razor views, wwwroot, page controllers, JSON API (Controllers/Api), ChatHub
tests/SmartSupport-AI.Tests  xUnit tests
.github/workflows/ci.yml   build + test on every push / pull request
```

## Requirements
- .NET 10 SDK, SQL Server (LocalDB works), Visual Studio 2026 / VS 2022 with .NET 10 support or the `dotnet` CLI.
- Optional: Google Gemini API key.

## Run locally

All secrets go into **user-secrets** (never into files in the repo). From `src/SmartSupport-AI.PL`:

```bash
dotnet user-secrets set "Seed:AdminEmail"    "admin@example.com"
dotnet user-secrets set "Seed:AdminPassword" "<strong password>"
dotnet user-secrets set "Seed:AgentEmail"    "agent@example.com"
dotnet user-secrets set "Seed:AgentPassword" "<strong password>"
dotnet user-secrets set "Gemini:ApiKey"      "<your key>"
# optional demo content: ~120 Egyptian customers + ~300 orders in every status (all use the demo password below),
# help articles / policies for the assistant, and one demo customer with an order in every status
dotnet user-secrets set "Seed:DemoData"             "true"
dotnet user-secrets set "Seed:DemoCustomerEmail"    "customer@example.com"
dotnet user-secrets set "Seed:DemoCustomerPassword" "<strong password>"
```

Then `dotnet run` (or F5 with `SmartSupport-AI.PL` as startup project) → http://localhost:5005.
In Development the database is created/migrated automatically (`Database:AutoMigrate`). Elsewhere run
`dotnet ef database update --project src/SmartSupport-AI.DAL --startup-project src/SmartSupport-AI.PL`.
Default connection string is LocalDB; override with `ConnectionStrings:DefaultConnection` (user-secrets or env var `ConnectionStrings__DefaultConnection`).

Passwords must satisfy ASP.NET Identity defaults (upper, lower, digit, symbol).

After the first start sign in as the demo customer, open **My orders** and click **Track** on any order. The shop
catalog (8 collections, 64 products) is created automatically even without `Seed:DemoData`.

## Roles and what they can do
| Role | Sign-in lands on | Features |
|---|---|---|
| Guest | `/` | browse, search, cart |
| Customer (self-registers) | `/` (shop), `/Orders`, `/Customer` (support centre) | checkout, order tracking (also by order number on `/Orders/Track`), cancel, AI chat bubble with human hand-off, refund requests, tickets, help articles |
| SupportAgent (seeded) | `/Agent` | ticket queue, take/resolve/close, read the conversation and reply, internal notes, customer lookup |
| Administrator (seeded) | `/Admin`, `/Manage` | shop back office (move orders along, edit price / stock) and: overview, create/publish articles and categories, edit AI model/confidence, edit policies, approve/reject refunds, activity log |

## Tests
```bash
dotnet test tests/SmartSupport-AI.Tests/SmartSupport-AI.Tests.csproj
```
Optional: `dotnet sln add tests/SmartSupport-AI.Tests/SmartSupport-AI.Tests.csproj` to show the tests in Visual Studio's Test Explorer.

## Security model
HTTP-only Identity cookie (`SmartSupport.Auth`, SameSite=Lax, `Secure` outside Development); antiforgery token on every POST; server-side role checks on every page and `/api` route; the customer id is always derived from the signed-in user; SignalR hub verifies the customer id; no tokens in browser storage; no secrets in the repo.

## Not included (see INTEGRATION_REPORT.md)
Forgot-password e-mail flow, attachments upload/download, editing existing article text, user management, production hosting.
