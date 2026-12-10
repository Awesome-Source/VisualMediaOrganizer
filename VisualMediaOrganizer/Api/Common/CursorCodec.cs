using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.Database.Queries;

namespace VisualMediaOrganizer.Api.Common;

/// <summary>Encodes keyset positions as opaque cursors (base64url JSON) and decodes them again.</summary>
public static class CursorCodec
{
    private sealed record CursorPayload(long? N, string? T, int I);

    public static string? Encode(KeysetPosition? position)
    {
        if (position == null)
        {
            return null;
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(new CursorPayload(position.Number, position.Text, position.Id));
        return WebEncoders.Base64UrlEncode(json);
    }

    public static KeysetPosition? Decode(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        try
        {
            var payload = JsonSerializer.Deserialize<CursorPayload>(WebEncoders.Base64UrlDecode(cursor));
            if (payload == null || (payload.N == null) == (payload.T == null))
            {
                throw new FormatException("Incomplete cursor.");
            }

            return new KeysetPosition(payload.N, payload.T, payload.I);
        }
        catch (Exception exception) when (exception is FormatException or JsonException or DecoderFallbackException)
        {
            throw new DomainValidationException("The cursor is invalid. Load the list again from the start.");
        }
    }
}
