using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Api;

[TestClass]
public sealed class CursorCodecTests
{
    [TestMethod]
    public void NumericAndTextPositions_RoundTrip()
    {
        var number = new KeysetPosition(638400000000000000, null, 42);
        var text = new KeysetPosition(null, "ÖLBERG.JPG", 7);

        Assert.AreEqual(number, CursorCodec.Decode(CursorCodec.Encode(number)));
        Assert.AreEqual(text, CursorCodec.Decode(CursorCodec.Encode(text)));
    }

    [TestMethod]
    public void NoCursor_MeansTheFirstPage()
    {
        Assert.IsNull(CursorCodec.Encode(null));
        Assert.IsNull(CursorCodec.Decode(null));
        Assert.IsNull(CursorCodec.Decode(""));
    }

    [TestMethod]
    [DataRow("not a cursor!")]
    [DataRow("eyJJIjoxfQ")] // {"I":1}: neither a number nor a text value
    public void InvalidCursors_AreRejected(string cursor)
    {
        AssertEx.Throws<DomainValidationException>(() => CursorCodec.Decode(cursor));
    }
}
