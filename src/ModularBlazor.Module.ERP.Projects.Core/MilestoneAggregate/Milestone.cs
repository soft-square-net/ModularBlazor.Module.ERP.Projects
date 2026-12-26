using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;

namespace ModularBlazor.Module.ERP.Projects.Core.MilestoneAggregate;

public enum MilestoneStatus
{
    /// <summary>Not yet reached: its name, amount and date may change, and it may be deleted.</summary>
    Open,

    /// <summary>Reached, confirmed by a person; it can now be billed.</summary>
    Done
}

/// <summary>What a milestone is as typed.</summary>
public sealed record MilestoneDetails(string? NameEn, string? NameAr, decimal Amount, DateOnly DueDate);

/// <summary>
/// A step of a **fixed-price** project that is billed when it is reached: a name, an amount (before tax, in the project's currency) and a due date. A person marks it done, and the
/// person and the time are kept; a billing run then bills every milestone that is done and not yet billed. Whether it has been billed is not kept here but by the billing marks, so a
/// cancelled invoice frees it.
/// </summary>
public sealed class Milestone : AggregateRoot<int>, ITenantOwned
{
    public const decimal MaxAmount = 999_999_999_999m;

    private Milestone() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string ProjectCode { get; private set; } = "";

    /// <summary>1, 2, 3 ... within the project: the next number after the highest one there is.</summary>
    public int Number { get; private set; }

    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public decimal Amount { get; private set; }
    public DateOnly DueDate { get; private set; }
    public MilestoneStatus Status { get; private set; }
    public DateTimeOffset? DoneAt { get; private set; }
    public string? DoneBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public int Version { get; private set; }

    public static Milestone Create(Project project, int number, MilestoneDetails details, string? user, DateTimeOffset at)
    {
        if (project.BillingType != BillingType.FixedPrice) throw new DomainException("Only a fixed-price project has milestones.");
        if (!project.IsOpen) throw new DomainException("A completed or cancelled project takes no new milestone.");
        var milestone = new Milestone
        {
            CompanyCode = project.CompanyCode, ProjectCode = project.Code, Number = number, CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user"), Status = MilestoneStatus.Open
        };
        milestone.Apply(details);
        return milestone;
    }

    public void Edit(MilestoneDetails details)
    {
        EnsureOpen("changed");
        Apply(details);
        Version++;
    }

    /// <summary>The person who confirms it. The project must be running (active or on hold).</summary>
    public void MarkDone(Project project, string? user, DateTimeOffset at)
    {
        EnsureOpen("marked done");
        if (project.Status is not (ProjectStatus.Active or ProjectStatus.OnHold)) throw new DomainException("A milestone is marked done while the project is active or on hold.");
        (Status, DoneAt, DoneBy) = (MilestoneStatus.Done, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    /// <summary>Takes a milestone back to open (it was marked done by mistake). The caller has checked that it is not billed.</summary>
    public void Reopen()
    {
        if (Status != MilestoneStatus.Done) throw new DomainException("Only a milestone that is done is reopened.");
        (Status, DoneAt, DoneBy) = (MilestoneStatus.Open, null, null);
        Version++;
    }

    public void EnsureDeletable()
    {
        if (Status != MilestoneStatus.Open) throw new DomainException("Only a milestone that is still open is deleted.");
    }

    private void EnsureOpen(string what)
    {
        if (Status != MilestoneStatus.Open) throw new DomainException($"A milestone that is done cannot be {what}; reopen it first.");
    }

    private void Apply(MilestoneDetails details)
    {
        var (en, ar) = Rules.Names(details.NameEn, details.NameAr);
        if (details.Amount <= 0 || details.Amount > MaxAmount) throw new DomainException("A milestone's amount is more than zero.");
        if (decimal.Round(details.Amount, 2) != details.Amount) throw new DomainException("An amount has at most 2 decimals.");
        if (details.DueDate.Year is < 2000 or > 2200) throw new DomainException("Check the milestone's due date.");
        (NameEn, NameAr, Amount, DueDate) = (en, ar, details.Amount, details.DueDate);
    }
}

public sealed class MilestonesOfProjectSpec : Specification<Milestone>
{
    public MilestonesOfProjectSpec(string company, string project) =>
        Query.Where(m => m.CompanyCode == company && m.ProjectCode == project).OrderBy(m => m.Number);
}

public sealed class MilestoneByNumberSpec : SingleResultSpecification<Milestone>
{
    public MilestoneByNumberSpec(string company, string project, int number) =>
        Query.Where(m => m.CompanyCode == company && m.ProjectCode == project && m.Number == number);
}

/// <summary>Milestones by their ids, to take the ones a billing run names.</summary>
public sealed class MilestonesDoneSpec : Specification<Milestone>
{
    public MilestonesDoneSpec(string company, string project) =>
        Query.Where(m => m.CompanyCode == company && m.ProjectCode == project && m.Status == MilestoneStatus.Done).OrderBy(m => m.Number);
}
