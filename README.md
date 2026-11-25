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
