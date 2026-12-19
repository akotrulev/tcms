using Microsoft.Extensions.Options;
using Npgsql;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Refuses a missing or malformed connection string, naming every problem at once and never the value
/// (it carries a password). <see cref="App"/> is what the web host requires; <see cref="Owner"/> is what
/// the <c>migrate</c> verb requires — the web host never holds the owner's credential (plan 025 D24).
/// </summary>
public sealed class ConnectionStringValidator : IValidateOptions<TcmsConnectionStrings>
{
    public static readonly ConnectionStringValidator App = new(nameof(TcmsConnectionStrings.App), strings => strings.App);

    public static readonly ConnectionStringValidator Owner = new(nameof(TcmsConnectionStrings.Owner), strings => strings.Owner);

    private readonly string key;
    private readonly Func<TcmsConnectionStrings, string> read;

    private ConnectionStringValidator(string key, Func<TcmsConnectionStrings, string> read)
    {
        this.key = key;
        this.read = read;
    }

    public ValidateOptionsResult Validate(string? name, TcmsConnectionStrings options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = Failures(read(options));
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private List<string> Failures(string value)
    {
        var setting = $"{TcmsConnectionStrings.SectionName}:{key}";
        if (string.IsNullOrWhiteSpace(value))
        {
            return [$"{setting} is required: set {TcmsConnectionStrings.SectionName}__{key} in the environment. No appsettings file carries a default."];
        }

        if (Parse(value) is not { } builder)
        {
            return [$"{setting} is not an Npgsql connection string."];
        }

        return new[]
            {
                (Keyword: nameof(builder.Host), Value: builder.Host),
                (Keyword: nameof(builder.Database), Value: builder.Database),
                (Keyword: nameof(builder.Username), Value: builder.Username),
            }
            .Where(part => string.IsNullOrWhiteSpace(part.Value))
            .Select(part => $"{setting} names no {part.Keyword}.")
            .ToList();
    }

    private static NpgsqlConnectionStringBuilder? Parse(string value)
    {
        try
        {
            return new NpgsqlConnectionStringBuilder(value);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
