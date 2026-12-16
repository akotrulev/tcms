namespace Tcms.Tenancy;

/// <summary>
/// The entities that carry a display key. The Java <c>DisplayKeys.EntityType</c>; its constant names are
/// the <c>key_sequence.entity_type</c> values (<c>CASE</c> … <c>DOC_PAGE</c>), mapped by <see cref="DisplayKeys.SequenceName"/>.
/// </summary>
public enum DisplayKeyEntityType
{
    Case,
    Suite,
    Plan,
    Run,
    DocPage,
}
