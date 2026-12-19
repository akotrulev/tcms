using Tcms.Project.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Project.UnitTests;

/// <summary>The entities' behaviour partials and the key allocation: what the Java entities and <c>ProjectKeys.Allocation</c> did.</summary>
[TestFixture]
public sealed class ProjectBehaviourTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 30, 0, TimeSpan.Zero);

    [TestCase("OLB", "project-6")]
    [TestCase("PAY", "project-1")]
    [TestCase("ACME", "project-3")]
    [TestCase("ZZZZZZZZZZ", "project-1")]
    public void Should_DrawTheJavaColour_When_NoColourIsSent(string key, string color) =>
        Assert.That(ProjectEntity.DefaultColorFor(key), Is.EqualTo(color), "Java's String.hashCode, floorMod 8 — a negative hash included");

    [Test]
    public void Should_StartLiveAndUncoloured_When_AProjectIsCreated()
    {
        var project = ProjectEntity.Create(TestIds.Next(), TestIds.Next(), "OLB", "Online Banking", null, Now);

        Assert.Multiple(() =>
        {
            Assert.That(project.IsArchived, Is.False);
            Assert.That(project.Color, Is.EqualTo("project-6"));
            Assert.That(project.CreatedAt, Is.EqualTo(Now.UtcDateTime));
            Assert.That(ProjectEntity.Colors, Has.Count.EqualTo(8));
        });
    }

    [Test]
    public void Should_BumpTheVersionOnlyOnAChange_When_AStoredProjectIsMovedToAClient()
    {
        var project = ProjectEntity.Create(TestIds.Next(), TestIds.Next(), "OLB", "Online Banking", null, Now);
        var client = TestIds.Next();

        project.MoveToClient(null);
        project.MoveToClient(client);
        project.MoveToClient(client);
        var attached = (project.ClientId, project.LockVersion);
        project.MoveToClient(null);

        Assert.Multiple(() =>
        {
            Assert.That(attached, Is.EqualTo(((Guid?)client, 1L)));
            Assert.That(project.ClientId, Is.Null);
            Assert.That(project.LockVersion, Is.EqualTo(2));
        });
    }

    [Test]
    public void Should_StampAndClearTheArchiveAndBumpTheVersion_When_ArchivedThenRestored()
    {
        var project = ProjectEntity.Create(TestIds.Next(), TestIds.Next(), "OLB", "Online Banking", null, Now);

        project.Archive(Now);
        var archivedAt = project.ArchivedAt;
        project.Unarchive();
        project.Recolor("project-2");

        Assert.Multiple(() =>
        {
            Assert.That(archivedAt, Is.EqualTo(Now.UtcDateTime));
            Assert.That(project.IsArchived, Is.False);
            Assert.That(project.Color, Is.EqualTo("project-2"));
            Assert.That(project.LockVersion, Is.EqualTo(3));
        });
    }

    [Test]
    public void Should_HoldTheDefaults_When_SettingsAreFirstCreated()
    {
        var projectId = TestIds.Next();

        var settings = ProjectSettings.Initial(TestIds.Next(), projectId, Now);

        Assert.Multiple(() =>
        {
            Assert.That(settings.ToSettings(), Is.EqualTo(ProjectSettings.Defaults));
            Assert.That(settings.TrackTime, Is.True);
            Assert.That(settings.UpdatedBy, Is.Null);
            Assert.That(settings.ProjectId, Is.EqualTo(projectId));
        });
    }

    [Test]
    public void Should_ReplaceEverySetting_When_TheyAreApplied()
    {
        var settings = ProjectSettings.Initial(TestIds.Next(), TestIds.Next(), Now);
        var actor = TestIds.Next();
        var policy = new ReviewSettings(true, true, true, true, 3, true, EditAfterApprovalMode.ReReview, true, true);

        settings.Apply(policy, false, actor, Now.AddHours(1));

        Assert.Multiple(() =>
        {
            Assert.That(settings.ToSettings(), Is.EqualTo(policy));
            Assert.That(settings.TrackTime, Is.False);
            Assert.That(settings.UpdatedBy, Is.EqualTo(actor));
            Assert.That(settings.UpdatedAt, Is.EqualTo(Now.AddHours(1).UtcDateTime));
        });
    }

    [Test]
    public void Should_NestTheChildsPathUnderTheParents_When_AValueHasAParent()
    {
        var parent = ClassificationValue.Create(TestIds.Next(), Guid.Empty, Guid.Empty, null, null, "支付", null, 0);
        var child = ClassificationValue.Create(TestIds.Next(), Guid.Empty, Guid.Empty, parent.Id, parent.Path.ToString(), "Refunds", "#334455", 1);

        Assert.Multiple(() =>
        {
            Assert.That(parent.Path.ToString(), Does.Match("^v[0-9a-f]{32}$"), "an id-derived label, whatever the name");
            Assert.That(child.Path.ToString(), Is.EqualTo($"{parent.Path}.{ClassificationValue.LabelOf(child.Id)}"));
        });
    }

    [Test]
    public void Should_RenameAndRetireInPlace_When_AValueChanges()
    {
        var value = ClassificationValue.Create(TestIds.Next(), Guid.Empty, Guid.Empty, null, null, "Old", null, 0);
        var path = value.Path;

        value.Rename("New", "#000000");
        value.Retire(Now);

        Assert.Multiple(() =>
        {
            Assert.That((value.Name, value.Color, value.Path), Is.EqualTo(("New", "#000000", path)), "a rename keeps the path");
            Assert.That(value.DeletedAt, Is.EqualTo(Now.UtcDateTime));
        });
    }

    [Test]
    public void Should_ReplaceTheValuesButKeepTheCreator_When_ARepositoryIsEdited()
    {
        var creator = TestIds.Next();
        var editor = TestIds.Next();
        var row = ProjectRepo.Add(TestIds.Next(), Guid.Empty, Guid.Empty, 2, new ProjectRepoValues("a", "u", "main", "/", "make"), creator, Now);

        row.Apply(new ProjectRepoValues("b", "v", "dev", "web", "npm test"), editor, Now.AddMinutes(5));

        Assert.Multiple(() =>
        {
            Assert.That((row.Name, row.Url, row.DefaultBranch, row.Subdirectory, row.BuildCommand), Is.EqualTo(("b", "v", "dev", "web", "npm test")));
            Assert.That((row.CreatedBy, row.UpdatedBy, row.Position), Is.EqualTo(((Guid?)creator, (Guid?)editor, 2)));
        });
    }

    [Test]
    public void Should_SpellTheKeysOfTheBlock_When_ABlockIsReserved()
    {
        var allocation = new ProjectKeyAllocation("OLB", 41, 3);

        Assert.Multiple(() =>
        {
            Assert.That(allocation.KeyAt(0), Is.EqualTo("OLB-41"));
            Assert.That(allocation.SeqAt(2), Is.EqualTo(43));
            Assert.That(() => allocation.SeqAt(3), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => allocation.KeyAt(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }
}
