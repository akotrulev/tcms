using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tcms.Staffing.Persistence;

/// <summary>
/// Beside the scaffolded <see cref="PersonProfileConfiguration"/>, which a re-scaffold overwrites: a column with a constant default
/// is otherwise left out of the insert when the value is the CLR default, so a first profile of 0 hours was stored as 40.
/// </summary>
internal sealed class PersonProfileValuesConfiguration : IEntityTypeConfiguration<PersonProfile>
{
    public void Configure(EntityTypeBuilder<PersonProfile> builder) =>
        builder.Property(e => e.WeeklyHours).ValueGeneratedNever();
}
