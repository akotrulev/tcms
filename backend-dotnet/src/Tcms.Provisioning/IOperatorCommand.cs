namespace Tcms.Provisioning;

/// <summary>
/// One operator verb: parsing and reporting only, every decision in its service — the Java commands' split. A singleton;
/// it opens the scopes its work needs through <c>ChildScopes</c>, so its caller's scope never gains a company.
/// </summary>
internal interface IOperatorCommand
{
    /// <summary>The verb, one of <see cref="OperatorCommands.All"/>.</summary>
    string Name { get; }

    /// <summary>The span a run is recorded under, from <see cref="ProvisioningTelemetry"/>.</summary>
    string SpanName { get; }

    string Usage { get; }

    /// <exception cref="OperatorUsageException">An argument is missing or malformed; nothing was run.</exception>
    Task<OperatorAnswer> RunAsync(OperatorOptions options, CancellationToken cancellationToken);
}
