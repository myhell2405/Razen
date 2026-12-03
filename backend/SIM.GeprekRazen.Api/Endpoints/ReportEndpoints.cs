using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class ReportEndpoints
{
    public static RouteGroupBuilder MapReportEndpoints(this RouteGroupBuilder api)
    {
        var reports = api.MapGroup("/reports")
            .WithTags("Reports & Analytics")
            .RequireAuthorization();

        reports.MapGet("/dashboard", async Task<IResult> (
                Guid? branchId,
                DateOnly? startDate,
                DateOnly? endDate,
                HttpContext context,
                IReportService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }
                if (!IsValidRange(startDate, endDate))
                {
                    return InvalidDateRange();
                }
                var includeFinancials = context.User.IsInRole("Owner") || context.User.IsInRole("Admin");
                var report = await service.GetDashboardAsync(
                    scopedBranchId,
                    startDate,
                    endDate,
                    includeFinancials,
                    cancellationToken);
                return TypedResults.Ok(report);
            })
            .WithName("GetAnalyticsDashboard")
            .WithSummary("Get executive analytics or an employee's own-branch sales and shift summary.")
            .WithDescription("Owner/Admin receive financial KPIs and analytics. Employees are limited to sales and open-shift summaries for their assigned branch.")
            .Produces<DashboardReportResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        reports.MapGet("/profit-loss", async Task<IResult> (
                Guid? branchId,
                DateOnly? startDate,
                DateOnly? endDate,
                HttpContext context,
                IReportService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }
                if (!IsValidRange(startDate, endDate))
                {
                    return InvalidDateRange();
                }
                return TypedResults.Ok(await service.GetProfitLossAsync(
                    scopedBranchId,
                    startDate,
                    endDate,
                    cancellationToken));
            })
            .RequireAuthorization("OwnerAdmin")
            .WithName("GetProfitLossReport")
            .WithSummary("Get a branch or consolidated profit-and-loss statement.")
            .Produces<ProfitLossReportResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        reports.MapGet("/discrepancies", async Task<IResult> (
                Guid? branchId,
                DateOnly? startDate,
                DateOnly? endDate,
                HttpContext context,
                IReportService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }
                if (!IsValidRange(startDate, endDate))
                {
                    return InvalidDateRange();
                }
                return TypedResults.Ok(await service.GetDiscrepanciesAsync(
                    scopedBranchId,
                    startDate,
                    endDate,
                    cancellationToken));
            })
            .RequireAuthorization("OwnerAdmin")
            .WithName("GetFinancialDiscrepancies")
            .WithSummary("Audit cashier cash differences and stock-opname variances.")
            .Produces<DiscrepanciesReportResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        reports.MapGet("/profit-loss/export", async Task<IResult> (
                Guid? branchId,
                DateOnly? startDate,
                DateOnly? endDate,
                HttpContext context,
                IReportService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }
                if (!IsValidRange(startDate, endDate))
                {
                    return InvalidDateRange();
                }
                var report = await service.GetProfitLossAsync(
                    scopedBranchId,
                    startDate,
                    endDate,
                    cancellationToken);
                var csv = ReportCsvFormatter.Format(report);
                var preamble = Encoding.UTF8.GetPreamble();
                var content = preamble.Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
                var fileName = $"profit-loss-{report.StartDate:yyyyMMdd}-{report.EndDate:yyyyMMdd}.csv";
                return TypedResults.File(content, "text/csv; charset=utf-8", fileName);
            })
            .RequireAuthorization("OwnerAdmin")
            .WithName("ExportProfitLossReport")
            .WithSummary("Download the profit-and-loss statement and daily sales summary as CSV.")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return api;
    }

    private static bool IsValidRange(DateOnly? startDate, DateOnly? endDate) =>
        !startDate.HasValue || !endDate.HasValue || startDate.Value <= endDate.Value;

    private static IResult InvalidDateRange() =>
        TypedResults.Problem(
            title: "Invalid date range",
            detail: "startDate must be earlier than or equal to endDate.",
            statusCode: StatusCodes.Status400BadRequest);
}

internal static class ReportCsvFormatter
{
    public static string Format(ProfitLossReportResponse report)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Section,Metric,Category,Count,Amount");
        Append(csv, "Profit and Loss", "Revenue", "", "", report.Revenue);
        Append(csv, "Profit and Loss", "COGS", "", "", report.TotalCogs);
        Append(csv, "Profit and Loss", "Gross Profit", "", "", report.GrossProfit);
        Append(csv, "Profit and Loss", "Gross Margin (%)", "", "", report.GrossMarginPercentage);
        Append(csv, "Profit and Loss", "Operating Expenses", "", "", report.OperatingExpenses);
        Append(csv, "Profit and Loss", "Waste and Staff Meal Cost", "", "", report.WasteAndStaffMealCost);
        Append(csv, "Profit and Loss", "Net Profit", "", "", report.NetProfit);
        csv.AppendLine();
        csv.AppendLine("Revenue by order type");
        csv.AppendLine("Order Type,Order Count,Revenue");
        foreach (var item in report.RevenueByOrderType)
        {
            csv.AppendLine($"{Quote(item.OrderType.ToString())},{item.OrderCount},{Number(item.Revenue)}");
        }
        csv.AppendLine();
        csv.AppendLine("Revenue by payment method");
        csv.AppendLine("Payment Method,Order Count,Revenue");
        foreach (var item in report.RevenueByPaymentMethod)
        {
            csv.AppendLine($"{Quote(item.PaymentMethod.ToString())},{item.OrderCount},{Number(item.Revenue)}");
        }
        csv.AppendLine();
        csv.AppendLine("Operating expenses by category");
        csv.AppendLine("Category,Amount");
        foreach (var item in report.ExpensesByCategory)
        {
            csv.AppendLine($"{Quote(item.Category.ToString())},{Number(item.Amount)}");
        }
        csv.AppendLine();
        csv.AppendLine("Waste and staff meal cost");
        csv.AppendLine("Movement Type,Cost");
        foreach (var item in report.StockCostsByMovementType)
        {
            csv.AppendLine($"{Quote(item.MovementType.ToString())},{Number(item.Cost)}");
        }
        csv.AppendLine();
        csv.AppendLine("Daily sales summary");
        csv.AppendLine("Date,Branch,Order Count,Revenue");
        foreach (var item in report.DailySalesSummary)
        {
            csv.AppendLine($"{item.Date:yyyy-MM-dd},{Quote(item.BranchName)},{item.OrderCount},{Number(item.Revenue)}");
        }
        return csv.ToString();
    }

    private static void Append(
        StringBuilder csv,
        string section,
        string metric,
        string category,
        string count,
        decimal amount) =>
        csv.AppendLine($"{Quote(section)},{Quote(metric)},{Quote(category)},{count},{Number(amount)}");

    private static string Number(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Quote(string value) =>
        $"\"{value.Replace("\"", "\"\"")}\"";
}
