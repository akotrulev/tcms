using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tcms.Tenancy.UnitTests;

internal sealed class InstanceProbeConfiguration : IEntityTypeConfiguration<InstanceProbe>
{
    public void Configure(EntityTypeBuilder<InstanceProbe> builder)
    {
        builder.ToTable("instance_probe");
        builder.HasKey(probe => probe.Id);
        builder.Property(probe => probe.Id).HasColumnName("id");
    }
}
