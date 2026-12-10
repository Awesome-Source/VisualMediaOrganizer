using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;

namespace VisualMediaOrganizer.Application.Scanning;

/// <summary>An aggregated, classified item ready to be written as a StagedItem.</summary>
public sealed record ClassifiedStagedItem(AggregatedStagedItem Item, StagingClassification Classification)
{
    public MediaFileData File { get; } = new(
        Item.Representative.Sha256,
        Item.Representative.FileSize,
        Item.Representative.CreatedUtc,
        Item.Representative.ModifiedUtc,
        Item.Representative.TimestampUtc,
        Item.Year,
        Item.Representative.FileType.MediaType,
        Item.Representative.FileName,
        Item.Representative.FileType.Extension,
        Item.Representative.FileType.MimeType,
        Item.Representative.Orientation);
}
