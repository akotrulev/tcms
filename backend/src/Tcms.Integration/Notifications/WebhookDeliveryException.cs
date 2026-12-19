namespace Tcms.Integration.Notifications;

/// <summary>A webhook post that did not arrive. Its message is redacted where it is composed: the address is the credential.</summary>
internal sealed class WebhookDeliveryException(string message, Exception? inner = null) : Exception(message, inner);
