namespace VisualMediaOrganizer.Application.Jobs;

/// <summary>A started background job: its id, and a task that completes when the job has finished.</summary>
public sealed record JobStart(int JobId, Task Completion);
