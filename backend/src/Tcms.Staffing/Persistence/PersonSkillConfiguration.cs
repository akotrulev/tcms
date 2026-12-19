using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Staffing.Persistence;

internal sealed class PersonSkillConfiguration : IEntityTypeConfiguration<PersonSkill>
{
    public void Configure(EntityTypeBuilder<PersonSkill> builder)
    {
        builder.ToTable("person_skill");

        builder.HasKey(e => new { e.CompanyId, e.UserId, e.SkillId }).HasName("person_skill_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.SkillId, e.UserId }, "ix_person_skill_skill");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.SkillId)
            .HasColumnName("skill_id");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Skill>().WithMany()
            .HasForeignKey(d => d.SkillId)
            .HasConstraintName("person_skill_skill_id_fkey");
    }
}
