namespace Tcms.Provisioning;

/// <summary>What a deployment script reads. The Java commands' codes.</summary>
internal static class OperatorExitCodes
{
    public const int Ok = 0;

    /// <summary>Nothing was written: the verb refused, or its transaction failed and rolled back.</summary>
    public const int Failed = 1;

    /// <summary>A missing or malformed argument: "you typed it wrong", apart from "it did not work".</summary>
    public const int Usage = 2;

    /// <summary><c>export-company</c> only: an archive exists, and a row in it names bytes that are not on disk.</summary>
    public const int Incomplete = 3;
}
