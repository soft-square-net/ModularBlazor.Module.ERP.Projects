namespace ModularBlazor.Module.ERP.Projects.UseCases;

public sealed record CompanyInfo(string Code, string NameEn, string NameAr, string BaseCurrency, bool IsActive, int Version);

public interface ICompanyLookup
{
    /// <summary>Null: MasterData has no such company, or the caller may not see it.</summary>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<CompanyInfo?> FindAsync(string code, CancellationToken ct);
}

public sealed class MasterDataUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

internal static class Stale
{
    public static string Message(string what) => $"{what} was changed by someone else; reload it and try again.";
}

/// <summary>A line of the draft invoice a billing run asks Finance for. The price is before tax; Finance works out the tax from the code.</summary>
public sealed record InvoiceDraftLine(string Description, decimal Quantity, decimal UnitPrice, string RevenueAccount, string? TaxCode);

/// <summary>The draft invoice a billing run asks Finance for. The reference is how Finance's events find the run again.</summary>
public sealed record InvoiceDraft(string Company, string CustomerCode, DateOnly Date, string Reference, string? Notes, IReadOnlyList<InvoiceDraftLine> Lines);

/// <summary>What Finance made: the draft invoice's id.</summary>
public sealed record InvoiceDraftResult(int Id);

/// <summary>Makes the draft invoice in Finance, through its API as the caller (Finance decides who may write invoices).</summary>
public interface IInvoiceDrafts
{
    /// <exception cref="InvoiceRefusedException">Finance would not make the invoice; the message says why.</exception>
    /// <exception cref="FinanceUnavailableException">Finance could not be reached.</exception>
    Task<InvoiceDraftResult> CreateAsync(InvoiceDraft draft, CancellationToken ct);
}

public sealed class InvoiceRefusedException(string message) : Exception(message);

public sealed class FinanceUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
