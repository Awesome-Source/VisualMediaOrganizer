using System.Globalization;
using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;

/// <summary>
/// A node of the review's collections tree, used as the <c>collection</c> filter of the staging grid:
/// <c>c:&lt;id&gt;</c> (assigned collection) or <c>d:&lt;name&gt;</c> (detected name).
/// </summary>
public sealed record StagedCollectionNode(StagedCollectionNodeKind Kind, int? CollectionId, string? Name)
{
    public static string ForCollection(int collectionId) => string.Create(CultureInfo.InvariantCulture, $"c:{collectionId}");

    public static string ForDetected(string name) => $"d:{name}";

    public static StagedCollectionNode Parse(string value)
    {
        if (value.Length > 2 && value[1] == ':')
        {
            var rest = value[2..];
            switch (value[0])
            {
                case 'c' when int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out var id):
                    return new StagedCollectionNode(StagedCollectionNodeKind.Assigned, id, null);
                case 'd':
                    return new StagedCollectionNode(StagedCollectionNodeKind.Detected, null, rest);
            }
        }

        throw new DomainValidationException($"'{value}' is not a valid collection filter. Use c:<id> or d:<name>.");
    }
}

public enum StagedCollectionNodeKind
{
    Assigned,
    Detected
}
