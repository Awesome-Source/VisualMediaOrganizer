using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Application.Collections;

/// <summary>Resolves the target collection of an action: an existing one of the year, or a new name (validated as in 3.3).</summary>
public sealed class CollectionResolver
{
    public const string ChooseOneTarget = "Specify either an existing collection or a new collection name.";

    private readonly CollectionRepository _collections;

    public CollectionResolver(CollectionRepository collections)
    {
        _collections = collections;
    }

    public Collection Require(IWithinTransactionExecutor tx, int collectionId)
    {
        return _collections.GetById(tx, collectionId)
            ?? throw new NotFoundException($"The collection {collectionId} does not exist.");
    }

    /// <summary>An existing collection that must belong to the given year (rule 4.2).</summary>
    public Collection RequireForYear(IWithinTransactionExecutor tx, int collectionId, int year)
    {
        var collection = Require(tx, collectionId);
        if (collection.Year != year)
        {
            throw new DomainValidationException($"The collection '{collection.Name}' belongs to {collection.Year}, not to {year}.");
        }

        return collection;
    }

    /// <summary>
    /// Returns the collection with exactly this name in the year, or creates it.
    /// A name that differs from an existing one only in case or Unicode form is rejected, naming the existing collection.
    /// </summary>
    public Collection GetOrCreate(IWithinTransactionExecutor tx, int year, string name, DateTime nowUtc)
    {
        CollectionNameValidator.EnsureValid(name);
        var existing = _collections.GetByYearAndNormalizedName(tx, year, SearchKey.From(name));
        if (existing != null)
        {
            if (string.Equals(existing.Name, name, StringComparison.Ordinal))
            {
                return existing;
            }

            throw CollectionNameConflict.ExistingCollection(existing.Name, year);
        }

        return _collections.Insert(tx, year, name, nowUtc);
    }

    /// <summary>Creates a new collection; any existing collection with the same normalized name in the year is a conflict.</summary>
    public Collection CreateNew(IWithinTransactionExecutor tx, int year, string name, DateTime nowUtc)
    {
        CollectionNameValidator.EnsureValid(name);
        var existing = _collections.GetByYearAndNormalizedName(tx, year, SearchKey.From(name));
        if (existing != null)
        {
            throw CollectionNameConflict.ExistingCollection(existing.Name, year);
        }

        return _collections.Insert(tx, year, name, nowUtc);
    }

    /// <summary>Resolves exactly one of an existing collection id (of the year) or a new name.</summary>
    public Collection Resolve(IWithinTransactionExecutor tx, int year, int? collectionId, string? newCollectionName, DateTime nowUtc)
    {
        if (collectionId.HasValue == (newCollectionName != null))
        {
            throw new DomainValidationException(ChooseOneTarget);
        }

        return collectionId.HasValue
            ? RequireForYear(tx, collectionId.Value, year)
            : GetOrCreate(tx, year, newCollectionName!, nowUtc);
    }
}
