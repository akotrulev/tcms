namespace Tcms.Billing;

/// <summary>A figure and the currency it is in, always together (019 D-l): two currencies are never added (plan 032 D3).</summary>
internal sealed record Money(decimal Amount, string Currency);
