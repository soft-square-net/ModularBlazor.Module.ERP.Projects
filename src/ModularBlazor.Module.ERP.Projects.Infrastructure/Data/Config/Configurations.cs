using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class PartyCopyConfiguration : IEntityTypeConfiguration<PartyCopy>
{
    public void Configure(EntityTypeBuilder<PartyCopy> party)
    {
        party.ToTable("parties");
        party.Property(p => p.Code).HasMaxLength(Rules.PartyCodeMaxLength);
        party.Property(p => p.NameEn).HasMaxLength(Rules.NameMaxLength);
        party.Property(p => p.NameAr).HasMaxLength(Rules.NameMaxLength);
        party.Ignore(p => p.CanBeBilled);
        party.HasIndex(p => new { p.TenantId, p.Code }).IsUnique();
    }
}

public sealed class EmployeeCopyConfiguration : IEntityTypeConfiguration<EmployeeCopy>
{
    public void Configure(EntityTypeBuilder<EmployeeCopy> employee)
    {
        employee.ToTable("employees");
        employee.Property(e => e.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        employee.Property(e => e.Number).HasMaxLength(Rules.PartyCodeMaxLength);
        employee.Property(e => e.NameEn).HasMaxLength(Rules.NameMaxLength);
        employee.Property(e => e.NameAr).HasMaxLength(Rules.NameMaxLength);
        employee.Property(e => e.Status).HasMaxLength(20);
        employee.Property(e => e.DepartmentPath).HasMaxLength(500);
        employee.Ignore(e => e.CanWork);
        employee.HasIndex(e => new { e.TenantId, e.CompanyCode, e.Number }).IsUnique();
    }
}

public sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> project)
    {
        project.ToTable("projects");
        project.Property(p => p.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        project.Property(p => p.Code).HasMaxLength(Rules.CodeMaxLength);
        project.Property(p => p.NameEn).HasMaxLength(Rules.NameMaxLength);
        project.Property(p => p.NameAr).HasMaxLength(Rules.NameMaxLength);
        project.Property(p => p.CustomerCode).HasMaxLength(Rules.PartyCodeMaxLength);
        project.Property(p => p.ManagerNumber).HasMaxLength(Rules.PartyCodeMaxLength);
        project.Property(p => p.Currency).HasMaxLength(3);
        project.Property(p => p.BillingType).HasConversion<string>().HasMaxLength(20);
        project.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        project.Property(p => p.CreatedBy).HasMaxLength(100);
        project.Property(p => p.ClosedBy).HasMaxLength(100);
        project.Property(p => p.ClosedReason).HasMaxLength(Rules.ReasonMaxLength);
        project.Property(p => p.Version).IsConcurrencyToken();
        project.Ignore(p => p.BudgetHours);
        project.Ignore(p => p.IsOpen);
        project.HasIndex(p => new { p.TenantId, p.CompanyCode, p.Code }).IsUnique();
        project.HasIndex(p => new { p.TenantId, p.CompanyCode, p.Status });
        project.OwnsMany(p => p.Tasks, task =>
        {
            task.ToTable("project_tasks");
            task.WithOwner().HasForeignKey("ProjectId");
            task.HasKey(t => t.Id);
            task.Property(t => t.NameEn).HasMaxLength(Rules.NameMaxLength);
            task.Property(t => t.NameAr).HasMaxLength(Rules.NameMaxLength);
            task.Property(t => t.BudgetHours).HasPrecision(18, 2);
            task.HasIndex("ProjectId", nameof(ProjectTask.Number)).IsUnique();
        });
        project.Navigation(p => p.Tasks).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class RateConfiguration : IEntityTypeConfiguration<Rate>
{
    public void Configure(EntityTypeBuilder<Rate> rate)
    {
        rate.ToTable("rates");
        rate.Property(r => r.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        rate.Property(r => r.EmployeeNumber).HasMaxLength(Rules.PartyCodeMaxLength);
        rate.Property(r => r.ProjectCode).HasMaxLength(Rules.CodeMaxLength);
        rate.Property(r => r.CostRate).HasPrecision(18, 2);
        rate.Property(r => r.BillingRate).HasPrecision(18, 2);
        rate.Property(r => r.Role).HasMaxLength(Rules.RoleMaxLength);
        rate.Property(r => r.CreatedBy).HasMaxLength(100);
        rate.Property(r => r.Version).IsConcurrencyToken();
        rate.HasIndex(r => new { r.TenantId, r.CompanyCode, r.EmployeeNumber, r.ProjectCode, r.EffectiveFrom }).IsUnique();
    }
}
