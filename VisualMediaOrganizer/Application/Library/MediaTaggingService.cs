using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Application.Library;

/// <param name="Add">Names to add; unknown names are created.</param>
/// <param name="Remove">Tag ids to remove.</param>
/// <param name="None">true marks the items as having none of the kind (removes all its tags), false clears that mark, null leaves it.</param>
public sealed record TagChangeRequest(
    IReadOnlyCollection<int> Ids,
    IReadOnlyCollection<string>? Add = null,
    IReadOnlyCollection<int>? Remove = null,
    bool? None = null);

/// <summary>
/// Adds and removes labels, locations or people on library items. The "none" mark (no label / no location / no person)
/// excludes tags of the same kind (rule 4.7). Item counters and tag usage counts are maintained in the same transaction.
/// </summary>
public sealed class MediaTaggingService
{
    private readonly LibraryActionScope _scope;
    private readonly TagRepository _tags;
    private readonly MediaTagRepository _mediaTags;

    public MediaTaggingService(LibraryActionScope scope, TagRepository tags, MediaTagRepository mediaTags)
    {
        _scope = scope;
        _tags = tags;
        _mediaTags = mediaTags;
    }

    public void Apply(TagKind kind, TagChangeRequest request)
    {
        MediaSelection.RequireIds(request.Ids);
        var names = (request.Add ?? Array.Empty<string>()).Select(TagNameRules.Normalize).Distinct(StringComparer.Ordinal).ToList();
        var removeIds = (request.Remove ?? Array.Empty<int>()).Distinct().ToList();

        if (request.None == true && names.Count > 0)
        {
            throw new DomainValidationException($"'{NoneName(kind)}' cannot be combined with other entries.");
        }

        _scope.Run(movesFiles: false, (tx, now) =>
        {
            var selectionId = MediaSelection.Create(tx, request.Ids, now);
            var affected = new HashSet<int>();

            foreach (var removeId in removeIds)
            {
                var tag = _tags.GetById(tx, kind, removeId) ?? throw new NotFoundException($"The {kind.ToString().ToLowerInvariant()} {removeId} does not exist.");
                _mediaTags.RemoveFromSelection(tx, kind, selectionId, tag.Id);
                affected.Add(tag.Id);
            }

            if (request.None == true)
            {
                affected.UnionWith(_mediaTags.TagIdsOnSelection(tx, kind, selectionId));
                _mediaTags.RemoveAllFromSelection(tx, kind, selectionId);
                _mediaTags.SetNoneOnSelection(tx, kind, selectionId, true);
            }
            else if (request.None == false || names.Count > 0)
            {
                _mediaTags.SetNoneOnSelection(tx, kind, selectionId, false);
            }

            foreach (var name in names)
            {
                var tag = _tags.GetOrCreate(tx, kind, name);
                _mediaTags.AddToSelection(tx, kind, selectionId, tag.Id);
                _tags.Touch(tx, kind, tag.Id, now);
                affected.Add(tag.Id);
            }

            _mediaTags.RecountItems(tx, kind, selectionId, now);
            _tags.RecountUsage(tx, kind, affected);
            SelectionWriter.Delete(tx, selectionId);
        });
    }

    private static string NoneName(TagKind kind)
    {
        return kind switch
        {
            TagKind.Label => "No label",
            TagKind.Person => "No person",
            TagKind.Location => "No location",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }
}
