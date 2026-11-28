using SaigonBite.Core.Orders;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;

namespace SaigonBite.Data.Services;

/// <summary>One row of a report table: a label (category, payment method...) and an amount in VND.</summary>
public sealed record ReportRow(string Label, decimal Amount);

/// <summary>R1 - Revenue (FR27). Every figure comes from the stored order breakdown, never from the current menu.</summary>
public sealed record RevenueReport(
    DateTime From, DateTime To, int OrderCount,
    IReadOnlyList<ReportRow> ByCategory,
    IReadOnlyList<ReportRow> ByPayment,
    decimal FoodNet,          // sum of (S - Q - V)
    decimal DeliveryFees,     // sum of D
    decimal RushSurcharges,   // sum of R
    decimal RainSurcharges,   // sum of R2
    decimal Rounding,         // order totals are rounded to 1,000 VND, so this line reconciles the grand total
    decimal GrandTotal);      // sum of order totals

/// <summary>R2 - one row per hub (FR28).</summary>
public sealed record HubUtilizationRow(
    int HubId, string HubName,
    int OrdersHandled,                // orders that reached Confirmed
    double? AvgPrepMinutes,           // Ready minus Confirmed, only orders that reached Ready (null = no data)
    decimal CurrentLoadPercent,       // live value from HubLoadService
    int QuietKitchenCount);           // orders with Q > 0

public sealed record UtilizationReport(DateTime From, DateTime To, IReadOnlyList<HubUtilizationRow> Hubs);

/// <summary>
/// Admin-only reports. Orders are loaded into memory first and aggregated with LINQ, because the SQLite test
/// database cannot SUM decimals in SQL (A-09 for the category split).
/// </summary>
public sealed class ReportService
{
    private readonly AppDbContext _db;
    private readonly AuthorizationService _auth;
    private readonly HubLoadService _load;

    public ReportService(AppDbContext db, AuthorizationService auth, HubLoadService load)
    { _db = db; _auth = auth; _load = load; }

    private static (DateTime start, DateTime endExclusive) Range(DateTime from, DateTime to)
    {
        if (to.Date < from.Date) throw new BusinessRuleException("FR27", "The end date must not be before the start date.");
        return (from.Date, to.Date.AddDays(1));
    }

    public RevenueReport Revenue(Actor actor, DateTime from, DateTime to)
    {
        _auth.EnsureRole(actor, Role.Admin);
        var (start, end) = Range(from, to);

        var orders = _db.Orders
            .Include(o => o.Lines).ThenInclude(l => l.MenuItem).ThenInclude(m => m!.Brand)
            .Where(o => o.PlacedAt >= start && o.PlacedAt < end)
            .ToList()
            .Where(o => o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Failed)
            .ToList();

        // Category split (A-09): each order's net food amount S - Q - V is shared over its lines in proportion
        // to the line subtotals. The last line takes the remainder so the shares add up exactly.
        var byCategory = new Dictionary<string, decimal>();
        foreach (var o in orders)
        {
            var net = o.Subtotal - o.QuietDiscount - o.VoucherDiscount;
            var lines = o.Lines.OrderBy(l => l.Id).ToList();
            var lineSum = lines.Sum(l => l.LineSubtotal);
            decimal allocated = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var share = i == lines.Count - 1
                    ? net - allocated
                    : lineSum == 0 ? 0 : Math.Round(net * lines[i].LineSubtotal / lineSum, 2);
                allocated += share;
                var category = lines[i].MenuItem?.Brand?.Category ?? "Other";
                byCategory[category] = byCategory.GetValueOrDefault(category) + share;
            }
        }

        var byPayment = orders.GroupBy(o => o.PaymentMethodCode)
            .Select(g => new ReportRow(g.Key, g.Sum(o => o.Total)))
            .OrderBy(r => r.Label).ToList();

        var foodNet = orders.Sum(o => o.Subtotal - o.QuietDiscount - o.VoucherDiscount);
        var d = orders.Sum(o => o.DeliveryFee);
        var r = orders.Sum(o => o.RushSurcharge);
        var r2 = orders.Sum(o => o.RainSurcharge);
        var grand = orders.Sum(o => o.Total);

        return new RevenueReport(start, to.Date, orders.Count,
            byCategory.OrderBy(kv => kv.Key).Select(kv => new ReportRow(kv.Key, kv.Value)).ToList(),
            byPayment, foodNet, d, r, r2,
            Rounding: grand - (foodNet + d + r + r2),
            GrandTotal: grand);
    }

    public UtilizationReport Utilization(Actor actor, DateTime from, DateTime to)
    {
        _auth.EnsureRole(actor, Role.Admin);
        var (start, end) = Range(from, to);

        var orders = _db.Orders
            .Include(o => o.History)
            .Where(o => o.PlacedAt >= start && o.PlacedAt < end)
            .ToList();
        var hubs = _db.Hubs.OrderBy(h => h.Name).ToList();

        var rows = new List<HubUtilizationRow>();
        foreach (var hub in hubs)
        {
            var mine = orders.Where(o => o.HubId == hub.Id).ToList();

            DateTime? At(Order o, OrderStatus s) =>
                o.History.Where(h => h.ToStatus == s).Select(h => (DateTime?)h.At).OrderBy(x => x).FirstOrDefault();

            var handled = mine.Count(o => At(o, OrderStatus.Confirmed) is not null);

            var prep = mine
                .Select(o => (conf: At(o, OrderStatus.Confirmed), ready: At(o, OrderStatus.Ready)))
                .Where(x => x.conf is not null && x.ready is not null)
                .Select(x => (x.ready!.Value - x.conf!.Value).TotalMinutes)
                .ToList();

            rows.Add(new HubUtilizationRow(
                hub.Id, hub.Name, handled,
                prep.Count == 0 ? (double?)null : Math.Round(prep.Average(), 1),
                _load.GetLoad(hub.Id).Percent,
                mine.Count(o => o.QuietDiscount > 0)));
        }
        return new UtilizationReport(start, to.Date, rows);
    }
}
