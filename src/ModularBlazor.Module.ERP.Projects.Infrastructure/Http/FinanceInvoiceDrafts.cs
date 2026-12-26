using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Tenancy;
using ModularBlazor.Module.ERP.Projects.UseCases;

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Http;

/// <summary>
/// <see cref="IInvoiceDrafts"/> over Finance's API, through the gateway, as the caller: Finance decides who may write customer invoices (the person needs
/// <c>erp-finance.sales.write</c>), and it checks the customer, the revenue account and the tax code itself. A refusal comes back with Finance's own words.
/// </summary>
public sealed class FinanceInvoiceDrafts(HttpClient http, IHttpContextAccessor accessor, ITenantContext tenant, IOptions<ProjectsOptions> options) : IInvoiceDrafts
{
    private sealed record Made(int Id);

    private sealed record Problem(string? Title, string? Detail);

    public async Task<InvoiceDraftResult> CreateAsync(InvoiceDraft draft, CancellationToken ct)
    {
        if (!Uri.TryCreate(options.Value.ApiBaseUrl, UriKind.Absolute, out var gateway) || gateway.Scheme is not ("http" or "https"))
            throw new FinanceUnavailableException("Projects:ApiBaseUrl is not set to an http(s) address");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{gateway.ToString().TrimEnd('/')}/api/erp-finance/sales/{Uri.EscapeDataString(draft.Company)}")
        {
            Content = JsonContent.Create(new
            {
                kind = "Invoice", partyCode = draft.CustomerCode, date = draft.Date, reference = draft.Reference, notes = draft.Notes,
                lines = draft.Lines.Select(l => new { description = l.Description, quantity = l.Quantity, unitPrice = l.UnitPrice, taxCode = l.TaxCode, revenueAccount = l.RevenueAccount })
            })
        };
        var incoming = accessor.HttpContext?.Request.Headers;
        if (incoming?.Authorization.ToString() is { Length: > 0 } authorization)
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        var tenantId = incoming?[TenancyNames.Header].ToString() is { Length: > 0 } header ? header : tenant.TenantId;
        if (tenantId is not null) request.Headers.TryAddWithoutValidation(TenancyNames.Header, tenantId);

        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new InvoiceRefusedException("you are not allowed to write customer invoices in Finance (erp-finance.sales.write).");
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new InvoiceRefusedException("Finance has no such company.");
            if ((int)response.StatusCode is >= 400 and < 500)
            {
                var problem = await Safe(() => response.Content.ReadFromJsonAsync<Problem>(new JsonSerializerOptions(JsonSerializerDefaults.Web), ct));
                throw new InvoiceRefusedException(problem?.Detail ?? problem?.Title ?? $"Finance answered {(int)response.StatusCode}.");
            }
            response.EnsureSuccessStatusCode();
            var made = await response.Content.ReadFromJsonAsync<Made>(new JsonSerializerOptions(JsonSerializerDefaults.Web), ct);
            return new InvoiceDraftResult(made?.Id ?? throw new FinanceUnavailableException("Finance gave no invoice back."));
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or NotSupportedException
                                      || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new FinanceUnavailableException($"Finance could not be reached: {e.Message}", e);
        }
    }

    private static async Task<T?> Safe<T>(Func<Task<T?>> read) where T : class
    {
        try { return await read(); }
        catch (Exception e) when (e is JsonException or NotSupportedException) { return null; }
    }
}
