# SaigonBite (Team F6) – Tier 3: ASP.NET Core MVC (.NET 10) + EF Core (Code First) + SQL Server

## First-time setup
```
dotnet new sln -n SaigonBite
dotnet sln add src/SaigonBite.Core tests/SaigonBite.Tests
dotnet test
```
Coverage of the pricing module (NFR7):
```
dotnet test --collect:"XPlat Code Coverage"
```

## Layout
- `src/SaigonBite.Core`  business layer: PricingService + PricingRules (BR1-BR14), payment Strategy classes, OrderStateMachine (BR15/16), HubRules
- `tests/SaigonBite.Tests`  xUnit tests; method names start with the Test ID from the Team Workbook (T-xx, S-xx)
- (next) `src/SaigonBite.Data` EF Core Code First, `src/SaigonBite.Web` MVC + Bootstrap + EN/VI

## Run the web app
```
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate --project src/SaigonBite.Data --startup-project src/SaigonBite.Web
dotnet run --project src/SaigonBite.Web
```
Then open http://localhost:5080 . The database `SaigonBite` is created on SQL Server LocalDB and filled with demo data at start-up.
Demo logins (password `Password1!`): `admin`, `kitchen1`, `shipper1`, customer `0901234567`, tourist `P1234567`.

## Features (UC1-UC6)
Customers: register (local / tourist), browse hubs and menus, checkout with price breakdown, pay, track, edit while Placed, cancel.
Kitchen Staff: confirm / prepare / ready / reject. Shippers: pick up / delivered (COD cash) / failed.
Admin: hubs and heavy-rain flag, orders (cancel Confirmed, assign shipper), users, menu and brands, vouchers.
Reports (Admin): R1 Revenue (`/Reports/Revenue`) and R2 Hub Utilization (`/Reports/Utilization`), both with a date range.
English / Vietnamese toggle (NFR3): EN and VI buttons in the header. Texts live in `src/SaigonBite.Web/Resources/SharedResource.resx` (English)
and `SharedResource.vi.resx` (Vietnamese); the English text is the key. Business messages are translated by `MessageTranslator`.
Numbers always use en-US so "4.2" km parses; only the UI culture switches to vi.
