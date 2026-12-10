namespace VisualMediaOrganizer.Domain.Common;

/// <summary>A request is blocked because another process is running or the state does not allow it (HTTP 409).</summary>
public class GuardConflictException : Exception
{
    public GuardConflictException(string reason)
        : base(reason)
    {
    }
}
