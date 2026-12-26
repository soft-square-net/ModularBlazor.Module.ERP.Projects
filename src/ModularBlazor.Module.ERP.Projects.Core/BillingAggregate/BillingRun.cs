namespace ModularBlazor.Module.ERP.Projects.Core.BillingAggregate;

/// <summary>What a billed item was: the kind of thing a billing run took, so it can be billed once.</summary>
public static class BillingSource
{
    /// <summary>A line of an approved timesheet (the item's id is the line's id).</summary>
    public const string Hours = "hours";

    /// <summary>A booked expense claim or supplier bill (a project cost row's id).</summary>
    public const string Cost = "cost";

    /// <summary>A milestone that is done.</summary>
    public const string Milestone = "milestone";
}

public enum RunStatus
{
    /// <summary>Made, with its lines and marks, not yet sent to Finance. May be discarded.</summary>
    Draft,

    /// <summary>Finance has made a draft invoice from it (the invoice's reference is the run's).</summary>
    Drafted,

    /// <summary>Finance posted the invoice.</summary>
    Invoiced,

    /// <summary>The lines are free again: the draft invoice was deleted in Finance, or credit notes took back the whole invoice. The run stays as history.</summary>
    Released
}

/// <summary>What a run's invoice line is as built.</summary>
public sealed record BillingLineDetails(string Description, decimal Quantity, decimal UnitPrice);

/// <summary>What a run took: one row per source, kept so it can never be billed twice.</summary>
public sealed record BillingItemDetails(string Source, int SourceId);

public sealed class BillingRunLine
{
    private BillingRunLine() { } // EF Core

    internal BillingRunLine(int lineNumber, string description, decimal quantity, decimal unitPrice) =>
        (LineNumber, Description, Quantity, UnitPrice, Net) = (lineNumber, description, quantity, unitPrice, decimal.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero));

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string Description { get; private set; } = "";
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Net { get; private set; }
}

/// <summary>The mark that a source was billed in this run: once, while the run is not released. A unique index on the source keeps a second run from taking it.</summary>
public sealed class BillingRunItem
{
    private BillingRunItem() { } // EF Core

    internal BillingRunItem(string source, int sourceId) => (Source, SourceId) = (source, sourceId);

    public int Id { get; private set; }

    /// <summary>A <see cref="BillingSource"/>.</summary>
    public string Source { get; private set; } = "";

    public int SourceId { get; private set; }
}

/// <summary>A credit note of the run's invoice that Finance posted.</summary>
public sealed class BillingRunCredit
{
    private BillingRunCredit() { } // EF Core

    internal BillingRunCredit(string number, decimal net) => (Number, Net) = (number, net);

    public int Id { get; private set; }
    public string Number { get; private set; } = "";
    public decimal Net { get; private set; }
}

/// <summary>
/// One billing of one project: the invoice lines that were built from the approved billable hours (at the billing rate of each day), the costs booked and the milestones that are done,
/// not billed before. The run takes its sources at once (a mark each, in <see cref="BillingRunItem"/>), so two runs can never bill the same hour; it is then sent to Finance as a draft
/// invoice, and Finance's events carry it on: posted (the invoice number), a credit note of it, or the draft deleted. The marks go when the run is released, which frees the lines.
/// </summary>
public sealed class BillingRun : AggregateRoot<int>, ITenantOwned
{
    public const int MaxLines = 200;
    public const int DescriptionMaxLength = 500;
    public const decimal MaxAmount = 999_999_999_999m;
    public const string ReferencePrefix = "PRJ:";

    private readonly List<BillingRunLine> _lines = [];
    private readonly List<BillingRunCredit> _credits = [];
    private readonly List<BillingRunItem> _items = [];

    private BillingRun() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";

    /// <summary>1, 2, 3 ... in the company.</summary>
    public int Number { get; private set; }

    public string ProjectCode { get; private set; } = "";
    public string CustomerCode { get; private set; } = "";

    /// <summary>The hours and costs of this period were billed (for a fixed-price run, the period is empty).</summary>
    public DateOnly? PeriodFrom { get; private set; }

    public DateOnly? PeriodTo { get; private set; }
    public DateOnly InvoiceDate { get; private set; }
    public RunStatus Status { get; private set; }

    /// <summary>What Finance's draft carries as its reference, and what its events carry back: <c>PRJ:{project}:{number}</c>.</summary>
    public string Reference { get; private set; } = "";

    public decimal Net { get; private set; }
    public int? FinanceDocumentId { get; private set; }
    public string? InvoiceNumber { get; private set; }
    public decimal? InvoicedNet { get; private set; }
    public decimal CreditedNet { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public string? SentBy { get; private set; }
    public DateTimeOffset? ReleasedAt { get; private set; }
    public string? ReleasedReason { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyList<BillingRunLine> Lines => _lines;
    public IReadOnlyList<BillingRunCredit> Credits => _credits;

    /// <summary>What the run holds as billed: empty once it is released.</summary>
    public IReadOnlyList<BillingRunItem> Items => _items;

    public static string ReferenceOf(string project, int number) => $"{ReferencePrefix}{project}:{number}";

    public static BillingRun Create(string company, int number, string project, string customer, DateOnly? from, DateOnly? to, DateOnly invoiceDate, IReadOnlyList<BillingLineDetails> lines, IReadOnlyList<BillingItemDetails> items, string? user, DateTimeOffset at)
    {
        if (lines.Count == 0) throw new DomainException("There is nothing to bill.");
        if (lines.Count > MaxLines) throw new DomainException($"A billing run is at most {MaxLines} invoice lines; bill a shorter period.");
        if (invoiceDate.Year is < 2000 or > 2200) throw new DomainException("Check the invoice date.");
        var run = new BillingRun
        {
            CompanyCode = Rules.PartyCode(company), Number = number, ProjectCode = Rules.Code(project), CustomerCode = Rules.PartyCode(customer), PeriodFrom = from, PeriodTo = to,
            InvoiceDate = invoiceDate, Status = RunStatus.Draft, CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user")
        };
        run.Reference = ReferenceOf(run.ProjectCode, number);
        foreach (var (line, i) in lines.Select((l, i) => (l, i)))
        {
            var description = line.Description?.Trim() ?? "";
            if (description.Length == 0) throw new DomainException($"Line {i + 1}: describe what is billed.");
            if (description.Length > DescriptionMaxLength) description = description[..DescriptionMaxLength];
            if (line.Quantity <= 0 || line.UnitPrice < 0 || line.Quantity > MaxAmount || line.UnitPrice > MaxAmount) throw new DomainException($"Line {i + 1}: the quantity is above zero and the price is not negative.");
            run._lines.Add(new BillingRunLine(i + 1, description, line.Quantity, line.UnitPrice));
        }
        run._items.AddRange(items.DistinctBy(i => (i.Source, i.SourceId)).Select(i => new BillingRunItem(i.Source, i.SourceId)));
        run.Net = run._lines.Sum(l => l.Net);
        if (run.Net <= 0 || run.Net > MaxAmount) throw new DomainException("A billing run's total is above zero.");
        return run;
    }

    /// <summary>Finance made the draft invoice.</summary>
    public void Sent(int financeDocumentId, string? user, DateTimeOffset at)
    {
        if (Status != RunStatus.Draft) throw new DomainException("Only a draft run is sent to Finance.");
        (Status, FinanceDocumentId, SentAt, SentBy) = (RunStatus.Drafted, financeDocumentId, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    /// <summary>
    /// Finance posted the invoice. Taken from a draft run too (Finance made the draft but the answer was lost on the way). Returns false when there is nothing to change: the run is
    /// already invoiced, or was released.
    /// </summary>
    public bool Invoiced(string invoiceNumber, decimal net)
    {
        if (Status is not (RunStatus.Draft or RunStatus.Drafted)) return false;
        (Status, InvoiceNumber, InvoicedNet) = (RunStatus.Invoiced, invoiceNumber.Trim(), net);
        Version++;
        return true;
    }

    /// <summary>
    /// A credit note of the invoice was posted. A credit note counted once (its number); when the credit notes together take back the whole invoice the run is released.
    /// Returns whether anything changed, and whether it was released.
    /// </summary>
    public (bool Changed, bool Released) Credited(string creditNumber, decimal net, DateTimeOffset at)
    {
        if (Status != RunStatus.Invoiced || _credits.Any(c => c.Number == creditNumber)) return (false, false);
        _credits.Add(new BillingRunCredit(creditNumber, net));
        CreditedNet += net;
        Version++;
        if (CreditedNet < InvoicedNet) return (true, false);
        Release("The invoice was taken back by credit notes.", at);
        return (true, true);
    }

    /// <summary>Frees the lines. A run that is already released stays so.</summary>
    public bool Release(string reason, DateTimeOffset at)
    {
        if (Status == RunStatus.Released) return false;
        (Status, ReleasedAt, ReleasedReason) = (RunStatus.Released, at, reason);
        _items.Clear();
        Version++;
        return true;
    }

    public void EnsureDiscardable()
    {
        if (Status != RunStatus.Draft) throw new DomainException("Only a run that was not sent to Finance is discarded.");
    }
}

public sealed class BillingRunByNumberSpec : SingleResultSpecification<BillingRun>
{
    public BillingRunByNumberSpec(string company, int number) =>
        Query.Where(r => r.CompanyCode == company && r.Number == number).Include(r => r.Lines).Include(r => r.Credits);
}

public sealed class BillingRunByReferenceSpec : SingleResultSpecification<BillingRun>
{
    public BillingRunByReferenceSpec(string company, string reference) =>
        Query.Where(r => r.CompanyCode == company && r.Reference == reference).Include(r => r.Lines).Include(r => r.Credits);
}

public sealed class BillingRunByInvoiceSpec : SingleResultSpecification<BillingRun>
{
    public BillingRunByInvoiceSpec(string company, string invoiceNumber) =>
        Query.Where(r => r.CompanyCode == company && r.InvoiceNumber == invoiceNumber).Include(r => r.Lines).Include(r => r.Credits);
}

/// <summary>The runs of a company, newest first, without their lines.</summary>
public sealed class BillingRunsSpec : Specification<BillingRun>
{
    public BillingRunsSpec(string company, string? project, RunStatus? status)
    {
        Query.Where(r => r.CompanyCode == company);
        if (!string.IsNullOrWhiteSpace(project)) { var code = Rules.PartyCode(project); Query.Where(r => r.ProjectCode == code); }
        if (status is { } s) Query.Where(r => r.Status == s);
        Query.OrderByDescending(r => r.Number).AsNoTracking();
    }
}

/// <summary>The last run made in a company, for the next number.</summary>
public sealed class LastBillingRunSpec : SingleResultSpecification<BillingRun>
{
    public LastBillingRunSpec(string company) => Query.Where(r => r.CompanyCode == company).OrderByDescending(r => r.Number).Take(1).AsNoTracking();
}

/// <summary>The runs of one project with the marks they hold (a released run holds none), to see what is already billed.</summary>
public sealed class BillingRunsOfProjectSpec : Specification<BillingRun>
{
    public BillingRunsOfProjectSpec(string company, string project) =>
        Query.Where(r => r.CompanyCode == company && r.ProjectCode == project).Include(r => r.Items).AsNoTracking();
}

/// <summary>The runs whose invoice was posted, without their lines or marks: what was billed (invoiced net less credit notes), by the invoice date.</summary>
public sealed class InvoicedRunsSpec : Specification<BillingRun>
{
    public InvoicedRunsSpec(string company, string? project, DateOnly? from, DateOnly? to)
    {
        Query.Where(r => r.CompanyCode == company && r.Status == RunStatus.Invoiced);
        if (!string.IsNullOrWhiteSpace(project)) { var code = Rules.PartyCode(project); Query.Where(r => r.ProjectCode == code); }
        if (from is { } f) Query.Where(r => r.InvoiceDate >= f);
        if (to is { } t) Query.Where(r => r.InvoiceDate <= t);
        Query.AsNoTracking();
    }
}

/// <summary>The runs that hold marks (not released), with the marks: which timesheet lines are billed.</summary>
public sealed class RunsHoldingMarksSpec : Specification<BillingRun>
{
    public RunsHoldingMarksSpec(string company) =>
        Query.Where(r => r.CompanyCode == company && r.Status != RunStatus.Released).Include(r => r.Items).AsNoTracking();
}
