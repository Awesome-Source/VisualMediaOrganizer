namespace VisualMediaOrganizer.Infrastructure.Database.Patches;

public sealed class Patch0002_Tags : SqlPatch
{
    public Patch0002_Tags()
        : base(2, "Labels, people and locations")
    {
    }

    protected override IEnumerable<string> Statements =>
        new[] { "Label", "Person", "Location" }.SelectMany(TagTable);

    private static IEnumerable<string> TagTable(string table) =>
    [
        $"""
        CREATE TABLE {table} (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Name TEXT NOT NULL UNIQUE,
            NameKey TEXT NOT NULL,
            {Timestamp("LastUsedUtc", nullable: true)},
            UsageCount INTEGER NOT NULL DEFAULT 0
        )
        """,
        $"CREATE INDEX IX_{table}_NameKey ON {table} (NameKey)",
        $"CREATE INDEX IX_{table}_LastUsedUtcTicks ON {table} (LastUsedUtcTicks)",
    ];
}
