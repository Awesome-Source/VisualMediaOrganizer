namespace VisualMediaOrganizer.Domain.Common;

/// <summary>A request violates a domain rule. Optionally lists the offending item ids.</summary>
public class DomainValidationException : Exception
{
    public IReadOnlyList<int> OffendingIds { get; }

    public DomainValidationException(string message, IEnumerable<int>? offendingIds = null)
        : base(message)
    {
        OffendingIds = offendingIds?.ToList() ?? [];
    }
}
