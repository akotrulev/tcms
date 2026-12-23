using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tcms.Assist.Persistence;

/// <summary>
/// A switched-off agent, or daily digest, must be inserted as <c>false</c>: the scaffold's column default would otherwise let
/// EF leave the CLR default out of the insert (plan 032 D24).
/// </summary>
internal sealed class ServerAgentValuesConfiguration : IEntityTypeConfiguration<ServerAgent>
{
    public void Configure(EntityTypeBuilder<ServerAgent> builder)
    {
        builder.Property(e => e.Enabled).ValueGeneratedNever();
        builder.Property(e => e.DailyDigest).ValueGeneratedNever();
    }
}
