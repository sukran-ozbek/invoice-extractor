namespace LedgerLens.Api.Review;

public enum IssueSeverity { Warning, Error }

/// <summary>Something a person should look at before approving a document.</summary>
/// <param name="Field">The field it is about, such as "total" or "lineItems[2].amount".</param>
/// <param name="Code">A stable code the front end can use, such as "total_mismatch".</param>
public sealed record ReviewIssue(string Field, string Code, IssueSeverity Severity, string Message);

public sealed record ReviewResult(IReadOnlyList<ReviewIssue> Issues)
{
    /// <summary>"ready" when nothing needs a look, otherwise "needs_review".</summary>
    public string Status => Issues.Count == 0 ? "ready" : "needs_review";
}
