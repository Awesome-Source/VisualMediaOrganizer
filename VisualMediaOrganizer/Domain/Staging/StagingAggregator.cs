using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Domain.Staging;

/// <summary>
/// Groups scanned files by hash and derives the staged data: the representative file (earliest timestamp),
/// the year, the detected collection of prestructured input, and the warnings.
/// </summary>
public static class StagingAggregator
{
    public static List<AggregatedStagedItem> Aggregate(
        IEnumerable<ScannedFile> files,
        string root,
        bool prestructured,
        TimeZoneInfo localTimeZone)
    {
        return files
            .GroupBy(f => f.Sha256, StringComparer.OrdinalIgnoreCase)
            .Select(group => AggregateGroup(group.ToList(), root, prestructured, localTimeZone))
            .ToList();
    }

    private static AggregatedStagedItem AggregateGroup(
        List<ScannedFile> group,
        string root,
        bool prestructured,
        TimeZoneInfo localTimeZone)
    {
        var ordered = group
            .OrderBy(f => f.TimestampUtc)
            .ThenBy(f => f.FullPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var representative = ordered[0];
        var sourcePaths = ordered.Select(f => f.FullPath).ToList();
        var timestampYear = LocalYear.Of(representative.TimestampUtc, localTimeZone);

        var warnings = new List<StagingWarning>();
        var detection = prestructured ? DetectCollection(ordered, root, representative.FullPath, warnings) : null;

        var year = timestampYear;
        var hasYearConflict = false;
        if (detection != null && detection.Location.Year != timestampYear)
        {
            year = detection.Location.Year;
            hasYearConflict = true;
            warnings.Add(StagingWarning.YearConflict(representative.FullPath, detection.Location.Year, timestampYear));
        }

        var isBrowserUnsupported = !representative.FileType.BrowserCanDisplay;
        if (isBrowserUnsupported)
        {
            warnings.Add(StagingWarning.BrowserUnsupported(representative.FullPath));
        }

        var item = new AggregatedStagedItem
        {
            Representative = representative,
            SourcePaths = sourcePaths,
            Year = year,
            DetectedYear = detection?.Location.Year,
            DetectedCollectionName = detection?.Location.CollectionName,
            HasYearConflict = hasYearConflict,
            PrefillCollectionName = detection is { IsValidName: true } ? detection.Location.CollectionName : null,
            IsBrowserUnsupported = isBrowserUnsupported,
        };
        item.Warnings.AddRange(warnings);
        return item;
    }

    private sealed record Detection(PrestructuredLocation Location, bool IsValidName);

    private static Detection? DetectCollection(
        List<ScannedFile> ordered,
        string root,
        string representativePath,
        List<StagingWarning> warnings)
    {
        var locations = ordered
            .Select(f => PrestructuredPathParser.Parse(root, f.FullPath))
            .OfType<PrestructuredLocation>()
            .DistinctBy(l => (l.Year, SearchKey.From(l.CollectionName)))
            .ToList();

        if (locations.Count == 0)
        {
            return null;
        }

        if (locations.Count > 1)
        {
            warnings.Add(StagingWarning.DuplicateConflict(
                representativePath,
                locations.Select(l => $"{l.Year}/{l.CollectionName}")));
            return null;
        }

        var location = locations[0];
        var nameError = CollectionNameValidator.Validate(location.CollectionName);
        if (nameError != null)
        {
            warnings.Add(StagingWarning.InvalidCollectionName(representativePath, location.CollectionName, nameError));
        }

        return new Detection(location, nameError == null);
    }
}
