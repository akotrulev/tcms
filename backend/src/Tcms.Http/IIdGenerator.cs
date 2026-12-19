namespace Tcms.Http;

/// <summary>Where new ids come from (plan 025 D11); <c>Guid.NewGuid()</c> is a banned symbol.</summary>
public interface IIdGenerator
{
    Guid NewId();
}
