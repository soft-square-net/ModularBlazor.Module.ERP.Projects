using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;

namespace ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;

public enum BillingType
{
    /// <summary>The hours and the costs booked are billed.</summary>
    TimeAndMaterials,

    /// <summary>Milestones are billed.</summary>
    FixedPrice,

    /// <summary>Never billed; the cost is the company's own.</summary>
    Internal
}

public enum ProjectStatus
{
    Draft,
    Active,
    OnHold,
    Completed,
    Cancelled
}

/// <summary>What a project is as typed. The company and the code are not here: they do not change.</summary>
public sealed record ProjectDetails(string? NameEn, string? NameAr, string? CustomerCode, string? ManagerNumber, DateOnly StartDate, DateOnly? EndDate, BillingType BillingType);

/// <summary>What a task is as typed.</summary>
public sealed record TaskDetails(string? NameEn, string? NameAr, int? ParentNumber, decimal BudgetHours);

/// <summary>
/// A piece of the project that hours are booked against. Numbered inside the project (1, 2, 3...), never renumbered. It may sit under one other task (one level only). It is switched off,
/// never deleted, so hours already booked keep a task to point to.
/// </summary>
public sealed class ProjectTask
{
    private ProjectTask() { } // EF Core

    internal ProjectTask(int number, string nameEn, string nameAr, int? parentNumber, decimal budgetHours) =>
        (Number, NameEn, NameAr, ParentNumber, BudgetHours, IsActive) = (number, nameEn, nameAr, parentNumber, budgetHours, true);

    public int Id { get; private set; }
    public int Number { get; private set; }
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";

    /// <summary>The number of the task this one sits under; null for a top task.</summary>
    public int? ParentNumber { get; private set; }

    /// <summary>The hours planned for this task (its own; a parent's budget does not add its children's).</summary>
    public decimal BudgetHours { get; private set; }

    public bool IsActive { get; private set; }

    internal void Change(string nameEn, string nameAr, int? parentNumber, decimal budgetHours) =>
        (NameEn, NameAr, ParentNumber, BudgetHours) = (nameEn, nameAr, parentNumber, budgetHours);

    internal void SetActive(bool active) => IsActive = active;
}

/// <summary>
/// A piece of work for a customer (or for the company itself), in one company: a code, names, a manager (an employee), dates, the company's currency and how it is billed. Draft, then
/// Active (it needs a manager who still works there, at least one active task and, unless it is internal, an active customer); Active and On hold swap; Completed and Cancelled are the end.
/// A project is never deleted once it has left Draft. Tasks are added, changed and switched off, never removed.
/// </summary>
public sealed class Project : AggregateRoot<int>, ITenantOwned
{
    public const int MaxTasks = 500;

    private readonly List<ProjectTask> _tasks = [];

    private Project() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string? CustomerCode { get; private set; }
    public string ManagerNumber { get; private set; } = "";
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }

    /// <summary>The company's base currency when the project was made (version 1 has no other).</summary>
    public string Currency { get; private set; } = "";

    public BillingType BillingType { get; private set; }
    public ProjectStatus Status { get; private set; }
    public IReadOnlyList<ProjectTask> Tasks => _tasks;

    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset? ActivatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public string? ClosedBy { get; private set; }

    /// <summary>Why the project was cancelled.</summary>
    public string? ClosedReason { get; private set; }

    public int Version { get; private set; }

    /// <summary>Hours planned on the tasks that are switched on.</summary>
    public decimal BudgetHours => _tasks.Where(t => t.IsActive).Sum(t => t.BudgetHours);

    public static Project Create(CompanyCopy company, string? code, ProjectDetails details, PartyCopy? customer, EmployeeCopy? manager, string? user, DateTimeOffset at)
    {
        if (!company.IsActive) throw new DomainException($"The company {company.Code} is not active.");
        var project = new Project
        {
            CompanyCode = company.Code, Code = Rules.Code(code), Currency = company.BaseCurrency, CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user"), Status = ProjectStatus.Draft
        };
        project.Apply(details, customer, manager);
        return project;
    }

    /// <summary>Changes what a project is as typed. The billing type changes only while it is a draft.</summary>
    public void Edit(ProjectDetails details, PartyCopy? customer, EmployeeCopy? manager)
    {
        if (Status is ProjectStatus.Completed or ProjectStatus.Cancelled) throw new DomainException("A completed or cancelled project cannot be changed.");
        if (Status != ProjectStatus.Draft && details.BillingType != BillingType) throw new DomainException("The billing type is changed only while the project is a draft.");
        Apply(details, customer, manager);
        Version++;
    }

    private void Apply(ProjectDetails details, PartyCopy? customer, EmployeeCopy? manager)
    {
        var (en, ar) = Rules.Names(details.NameEn, details.NameAr);
        if (manager is null || manager.CompanyCode != CompanyCode) throw new DomainException("The manager must be an employee of the company.");
        if (!manager.CanWork) throw new DomainException($"The manager {manager.Number} has left the company.");
        string? customerCode = null;
        if (details.BillingType == BillingType.Internal)
        {
            if (customer is not null || !string.IsNullOrWhiteSpace(details.CustomerCode)) throw new DomainException("An internal project has no customer.");
        }
        else if (customer is not null)
        {
            if (!customer.CanBeBilled) throw new DomainException($"The customer {customer.Code} must be an active customer.");
            customerCode = customer.Code;
        }
        if (details.EndDate is { } end && end < details.StartDate) throw new DomainException("The end date cannot be before the start date.");
        (NameEn, NameAr, CustomerCode, ManagerNumber, StartDate, EndDate, BillingType) = (en, ar, customerCode, manager.Number, details.StartDate, details.EndDate, details.BillingType);
    }

    /// <summary>Starts the project: it needs a customer (unless internal) who is still active, a manager who still works there and at least one active task.</summary>
    public void Activate(PartyCopy? customer, EmployeeCopy? manager, string? user, DateTimeOffset at)
    {
        if (Status != ProjectStatus.Draft) throw new DomainException("Only a draft project is activated.");
        if (BillingType != BillingType.Internal)
        {
            if (CustomerCode is null) throw new DomainException("A project that is billed needs a customer before it starts.");
            if (customer is not { CanBeBilled: true } || customer.Code != CustomerCode) throw new DomainException($"The customer {CustomerCode} must be an active customer.");
        }
        if (manager is not { CanWork: true } || manager.Number != ManagerNumber) throw new DomainException($"The manager {ManagerNumber} must still work in the company.");
        if (!_tasks.Any(t => t.IsActive)) throw new DomainException("A project needs at least one active task before it starts.");
        (Status, ActivatedAt) = (ProjectStatus.Active, at);
        Version++;
    }

    public void Hold()
    {
        if (Status != ProjectStatus.Active) throw new DomainException("Only an active project is put on hold.");
        Status = ProjectStatus.OnHold;
        Version++;
    }

    public void Resume()
    {
        if (Status != ProjectStatus.OnHold) throw new DomainException("Only a project on hold is resumed.");
        Status = ProjectStatus.Active;
        Version++;
    }

    public void Complete(string? user, DateTimeOffset at)
    {
        if (Status is not (ProjectStatus.Active or ProjectStatus.OnHold)) throw new DomainException("Only an active project, or one on hold, is completed.");
        (Status, ClosedAt, ClosedBy) = (ProjectStatus.Completed, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    public void Cancel(string? reason, string? user, DateTimeOffset at)
    {
        if (Status is ProjectStatus.Completed or ProjectStatus.Cancelled) throw new DomainException("A completed or cancelled project cannot be cancelled.");
        var text = Rules.Text(reason, Rules.ReasonMaxLength, "reason") ?? throw new DomainException("A cancellation needs a reason.");
        (Status, ClosedAt, ClosedBy, ClosedReason) = (ProjectStatus.Cancelled, at, Rules.Text(user, 100, "user"), text);
        Version++;
    }

    public void EnsureDeletable()
    {
        if (Status != ProjectStatus.Draft) throw new DomainException("Only a draft project is deleted; one that has started is kept.");
    }

    /// <summary>Hours are booked and tasks are planned while the project is not over.</summary>
    public bool IsOpen => Status is ProjectStatus.Draft or ProjectStatus.Active or ProjectStatus.OnHold;

    private void EnsureTasksCanChange()
    {
        if (!IsOpen) throw new DomainException("The tasks of a completed or cancelled project cannot be changed.");
    }

    public ProjectTask AddTask(TaskDetails details)
    {
        EnsureTasksCanChange();
        if (_tasks.Count >= MaxTasks) throw new DomainException($"A project has at most {MaxTasks} tasks.");
        var number = _tasks.Count == 0 ? 1 : _tasks.Max(t => t.Number) + 1;
        var (en, ar, parent, hours) = CheckTask(details, number);
        var task = new ProjectTask(number, en, ar, parent, hours);
        _tasks.Add(task);
        Version++;
        return task;
    }

    public ProjectTask EditTask(int number, TaskDetails details)
    {
        EnsureTasksCanChange();
        var task = Find(number);
        var (en, ar, parent, hours) = CheckTask(details, number);
        if (parent is not null && _tasks.Any(t => t.ParentNumber == number)) throw new DomainException("A task that has tasks under it cannot itself sit under another.");
        task.Change(en, ar, parent, hours);
        Version++;
        return task;
    }

    /// <summary>Switches a task off or on again. Switching off a task that still has an active task under it is refused; the last active task of an active project stays on.</summary>
    public ProjectTask SetTaskActive(int number, bool active)
    {
        EnsureTasksCanChange();
        var task = Find(number);
        if (task.IsActive == active) return task;
        if (active)
        {
            if (task.ParentNumber is { } parent && !Find(parent).IsActive) throw new DomainException("Switch on the task it sits under first.");
        }
        else
        {
            if (_tasks.Any(t => t.ParentNumber == number && t.IsActive)) throw new DomainException("Switch off the tasks under this one first.");
            if (Status is ProjectStatus.Active or ProjectStatus.OnHold && _tasks.Count(t => t.IsActive) == 1) throw new DomainException("A project that has started keeps at least one active task.");
        }
        task.SetActive(active);
        Version++;
        return task;
    }

    private ProjectTask Find(int number) => _tasks.FirstOrDefault(t => t.Number == number) ?? throw new DomainException($"There is no task {number} in the project {Code}.");

    private (string En, string Ar, int? Parent, decimal Hours) CheckTask(TaskDetails details, int number)
    {
        var (en, ar) = Rules.Names(details.NameEn, details.NameAr);
        var hours = Rules.Hours(details.BudgetHours, "budget");
        if (details.ParentNumber is { } p)
        {
            if (p == number) throw new DomainException("A task cannot sit under itself.");
            var parent = Find(p);
            if (parent.ParentNumber is not null) throw new DomainException("A task sits under a top task only (one level).");
            if (!parent.IsActive) throw new DomainException("A task cannot sit under a task that is switched off.");
        }
        return (en, ar, details.ParentNumber, hours);
    }
}

public sealed class ProjectByIdSpec : SingleResultSpecification<Project>
{
    public ProjectByIdSpec(string company, int id, bool withTasks = true)
    {
        Query.Where(p => p.CompanyCode == company && p.Id == id);
        if (withTasks) Query.Include(p => p.Tasks);
    }
}

public sealed class ProjectByCodeSpec : SingleResultSpecification<Project>
{
    public ProjectByCodeSpec(string company, string code, bool withTasks = false)
    {
        Query.Where(p => p.CompanyCode == company && p.Code == code);
        if (withTasks) Query.Include(p => p.Tasks); else Query.AsNoTracking();
    }
}

public sealed class ProjectsSpec : Specification<Project>
{
    public ProjectsSpec(string company, ProjectStatus? status, string? search)
    {
        Query.Where(p => p.CompanyCode == company);
        if (status is { } s) Query.Where(p => p.Status == s);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            Query.Where(p => p.Code.ToLower().Contains(text) || p.NameEn.ToLower().Contains(text) || p.NameAr.ToLower().Contains(text));
        }
        Query.Include(p => p.Tasks).OrderBy(p => p.Code).AsNoTracking();
    }
}

/// <summary>The company's projects with these codes, with their tasks (to check the lines of a timesheet).</summary>
public sealed class ProjectsByCodesSpec : Specification<Project>
{
    public ProjectsByCodesSpec(string company, IReadOnlyCollection<string> codes) =>
        Query.Where(p => p.CompanyCode == company && codes.Contains(p.Code)).Include(p => p.Tasks).AsNoTracking();
}
