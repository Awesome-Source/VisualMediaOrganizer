namespace VisualMediaOrganizer.Domain.Common;

/// <summary>A requested entity does not exist (HTTP 404).</summary>
public class NotFoundException : Exception
{
    public IReadOnlyList<int> MissingIds { get; }

    public NotFoundException(string message, IEnumerable<int>? missingIds = null)
        : base(message)
    {
        MissingIds = missingIds?.ToList() ?? [];
    }
}
