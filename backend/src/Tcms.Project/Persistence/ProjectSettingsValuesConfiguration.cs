using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tcms.Project.Persistence;

/// <summary>
/// "Never split" must be inserted as null: the scaffold's column default would otherwise let EF leave the CLR default out of
/// the insert, and a first settings write would store 9 (plan 032 D24).
/// </summary>
internal sealed class ProjectSettingsValuesConfiguration : IEntityTypeConfiguration<ProjectSettings>
{
    public void Configure(EntityTypeBuilder<ProjectSettings> builder) => builder.Property(e => e.ReleaseAreaLimit).ValueGeneratedNever();
}
