namespace Tcms.Assist.Persistence;

public sealed partial class ServerAgent
{
    public static ServerAgent SetUp(
        Guid id, Guid companyId, Guid projectId, string provider, string model, SealedKey key, bool enabled, long budget,
        Guid userId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Provider = provider,
            Model = model,
            KeyCiphertext = key.Ciphertext,
            KeyHint = key.Hint,
            Enabled = enabled,
            DailyDigest = true,
            MonthlyTokenBudget = budget,
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = userId,
        };

    /// <param name="key">The new key, or null to keep the stored one. A new key clears a vendor's refusal; nothing else does.</param>
    public void Change(string provider, string model, SealedKey? key, bool enabled, long budget, Guid userId, DateTimeOffset now)
    {
        Provider = provider;
        Model = model;
        Enabled = enabled;
        MonthlyTokenBudget = budget;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = userId;
        LockVersion++;
        if (key is null)
        {
            return;
        }

        KeyCiphertext = key.Ciphertext;
        KeyHint = key.Hint;
        KeyRefusedAt = null;
        KeyRefusedCode = null;
    }

    /// <param name="wanted">The <b>Daily digest</b> switch, or null to keep it.</param>
    public void SwitchDailyDigest(bool? wanted) => DailyDigest = wanted ?? DailyDigest;

    /// <summary>
    /// Records that the vendor refused the key a run started on <paramref name="runStartedAt"/> used. Ignored when the settings
    /// were saved since: the key refused may no longer be the stored one, and the next run will say so if it is.
    /// </summary>
    /// <returns>Whether the refusal was recorded.</returns>
    public bool RefuseKey(string code, DateTime runStartedAt, DateTimeOffset now)
    {
        if (UpdatedAt > runStartedAt)
        {
            return false;
        }

        KeyRefusedAt = now.UtcDateTime;
        KeyRefusedCode = code;
        LockVersion++;
        return true;
    }
}
