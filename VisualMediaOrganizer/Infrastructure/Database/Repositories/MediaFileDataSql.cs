using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Media;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Column list, parameters and mapping of the file data shared by MediaItem, IrrelevantItem and StagedItem.</summary>
internal static class MediaFileDataSql
{
    public const string Columns =
        "Sha256, FileSize, FileCreatedAtUtcTicks, FileCreatedAtUtcIso, FileModifiedAtUtcTicks, FileModifiedAtUtcIso, " +
        "FileTimestampUtcTicks, FileTimestampUtcIso, Year, MediaType, FileName, Extension, Orientation";

    public const string Values =
        "@Sha256, @FileSize, @FileCreatedAtUtcTicks, @FileCreatedAtUtcIso, @FileModifiedAtUtcTicks, @FileModifiedAtUtcIso, " +
        "@FileTimestampUtcTicks, @FileTimestampUtcIso, @Year, @MediaType, @FileName, @Extension, @Orientation";

    /// <summary>Adds the parameters of <see cref="Columns"/> plus @FileNameKey and @MimeType.</summary>
    public static Dictionary<string, object?> Parameters(MediaFileData file)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["@Sha256"] = file.Sha256,
            ["@FileSize"] = file.FileSize,
            ["@Year"] = file.Year,
            ["@MediaType"] = DbEnum.Text(file.MediaType),
            ["@FileName"] = file.FileName,
            ["@FileNameKey"] = SearchKey.From(file.FileName),
            ["@Extension"] = file.Extension,
            ["@MimeType"] = file.MimeType,
            ["@Orientation"] = file.Orientation,
        };
        DbTime.Add(parameters, "@FileCreatedAtUtc", file.FileCreatedAtUtc);
        DbTime.Add(parameters, "@FileModifiedAtUtc", file.FileModifiedAtUtc);
        DbTime.Add(parameters, "@FileTimestampUtc", file.FileTimestampUtc);
        return parameters;
    }

    /// <param name="hasMimeTypeColumn">False for StagedItem, whose MIME type comes from the file type registry.</param>
    public static MediaFileData Read(IRowParser row, bool hasMimeTypeColumn = true)
    {
        var extension = row.GetString("Extension");
        var mimeType = hasMimeTypeColumn
            ? row.GetString("MimeType")
            : FileTypeRegistry.TryGetByExtension(extension, out var fileType) ? fileType.MimeType : "application/octet-stream";

        return new MediaFileData(
            row.GetString("Sha256"),
            row.GetLong("FileSize"),
            DbTime.Read(row, "FileCreatedAtUtc"),
            DbTime.Read(row, "FileModifiedAtUtc"),
            DbTime.Read(row, "FileTimestampUtc"),
            row.GetInt("Year"),
            DbEnum.Parse<MediaType>(row.GetString("MediaType")),
            row.GetString("FileName"),
            extension,
            mimeType,
            row.GetNullableInt("Orientation"));
    }
}
