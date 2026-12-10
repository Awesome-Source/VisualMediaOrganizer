namespace VisualMediaOrganizer.Domain.Paths;

/// <summary>Yields candidate file names for collision handling: "a.jpg", "a (2).jpg", "a (3).jpg", …</summary>
public static class CollisionNameGenerator
{
    public static IEnumerable<string> Candidates(string fileName)
    {
        yield return fileName;

        var baseName = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var number = 2; ; number++)
        {
            yield return $"{baseName} ({number}){extension}";
        }
    }
}
