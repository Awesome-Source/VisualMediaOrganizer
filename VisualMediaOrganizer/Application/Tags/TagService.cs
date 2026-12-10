using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Application.Tags;

/// <summary>Create, rename, delete and merge labels, people and locations.</summary>
public sealed class TagService
{
    private readonly LibraryActionScope _scope;
    private readonly TagRepository _tags;
    private readonly MediaTagRepository _mediaTags;

    public TagService(LibraryActionScope scope, TagRepository tags, MediaTagRepository mediaTags)
    {
        _scope = scope;
        _tags = tags;
        _mediaTags = mediaTags;
    }

    public Tag Create(TagKind kind, string name)
    {
        var normalized = TagNameRules.Normalize(name);
        return _scope.Run(movesFiles: false, (tx, _) =>
        {
            var existing = _tags.GetByName(tx, kind, normalized);
            if (existing != null)
            {
                throw new TagNameTakenException(normalized, existing.Id);
            }

            return _tags.Insert(tx, kind, normalized);
        });
    }

    /// <summary>Renames a tag (case-sensitive). Renaming to an existing name throws <see cref="TagNameTakenException"/>, so a merge can be offered.</summary>
    public Tag Rename(TagKind kind, int tagId, string newName)
    {
        var normalized = TagNameRules.Normalize(newName);
        return _scope.Run(movesFiles: false, (tx, _) =>
        {
            var tag = Require(tx, kind, tagId);
            if (string.Equals(tag.Name, normalized, StringComparison.Ordinal))
            {
                return tag;
            }

            var existing = _tags.GetByName(tx, kind, normalized);
            if (existing != null)
            {
                throw new TagNameTakenException(normalized, existing.Id);
            }

            _tags.Rename(tx, kind, tag.Id, normalized);
            return tag with { Name = normalized, NameKey = SearchKey.From(normalized) };
        });
    }

    /// <summary>Deletes a tag and removes it from all items (their counters and flags are updated).</summary>
    public void Delete(TagKind kind, int tagId)
    {
        _scope.Run(movesFiles: false, (tx, now) =>
        {
            var tag = Require(tx, kind, tagId);
            var selectionId = CarryingItems(tx, kind, tag.Id, now);
            _tags.Delete(tx, kind, tag.Id); // cascades to the joins
            _mediaTags.RecountItems(tx, kind, selectionId, now);
            SelectionWriter.Delete(tx, selectionId);
        });
    }

    /// <summary>Moves every use of the source tag to the target tag and deletes the source.</summary>
    public void Merge(TagKind kind, int sourceTagId, int targetTagId)
    {
        if (sourceTagId == targetTagId)
        {
            throw new DomainValidationException("An entry cannot be merged into itself.");
        }

        _scope.Run(movesFiles: false, (tx, now) =>
        {
            var source = Require(tx, kind, sourceTagId);
            var target = Require(tx, kind, targetTagId);

            var selectionId = CarryingItems(tx, kind, source.Id, now);
            _mediaTags.CopyTagToItemsCarrying(tx, kind, source.Id, target.Id);
            _tags.Delete(tx, kind, source.Id);
            _mediaTags.RecountItems(tx, kind, selectionId, now);
            SelectionWriter.Delete(tx, selectionId);

            if (source.LastUsedUtc.HasValue && (!target.LastUsedUtc.HasValue || source.LastUsedUtc > target.LastUsedUtc))
            {
                _tags.Touch(tx, kind, target.Id, source.LastUsedUtc.Value);
            }

            _tags.RecountUsage(tx, kind, [target.Id]);
        });
    }

    /// <summary>A selection of the items carrying the tag.</summary>
    private static int CarryingItems(IWithinTransactionExecutor tx, TagKind kind, int tagId, DateTime nowUtc)
    {
        return SelectionWriter.CreateFromQuery(
            tx,
            MediaTagRepository.ItemsCarryingTagQuery(kind),
            new Dictionary<string, object?> { ["@TagId"] = tagId },
            nowUtc);
    }

    private Tag Require(IWithinTransactionExecutor tx, TagKind kind, int tagId)
    {
        return _tags.GetById(tx, kind, tagId)
            ?? throw new NotFoundException($"The {kind.ToString().ToLowerInvariant()} {tagId} does not exist.");
    }
}
