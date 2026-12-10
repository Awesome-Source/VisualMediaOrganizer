using VisualMediaOrganizer.Domain.Collections;

namespace VisualMediaOrganizer.Tests.Domain;

[TestClass]
public sealed class CollectionNameValidatorTests
{
    [TestMethod]
    [DataRow("Holiday Italy")]
    [DataRow("Italy 2023")]
    [DataRow("Ölberg & Co.x")]
    [DataRow("CONSOLE")]
    public void ValidNames_AreAccepted(string name)
    {
        Assert.IsNull(CollectionNameValidator.Validate(name));
    }

    [TestMethod]
    [DataRow("a\\b")]
    [DataRow("a/b")]
    [DataRow("a:b")]
    [DataRow("a*b")]
    [DataRow("a?b")]
    [DataRow("a\"b")]
    [DataRow("a<b")]
    [DataRow("a>b")]
    [DataRow("a|b")]
    [DataRow("a\tb")]
    [DataRow(" leading")]
    [DataRow("trailing ")]
    [DataRow("trailing dot.")]
    [DataRow("CON")]
    [DataRow("con")]
    [DataRow("NUL")]
    [DataRow("COM1")]
    [DataRow("LPT9")]
    [DataRow("AUX.txt")]
    [DataRow("")]
    [DataRow("   ")]
    public void InvalidNames_AreRejected(string name)
    {
        Assert.IsNotNull(CollectionNameValidator.Validate(name));
    }

    [TestMethod]
    public void MaximumLength_Is100Characters()
    {
        Assert.IsNull(CollectionNameValidator.Validate(new string('a', 100)));
        Assert.IsNotNull(CollectionNameValidator.Validate(new string('a', 101)));
    }

    [TestMethod]
    public void ConflictMessage_NamesTheExistingCollection()
    {
        Assert.AreEqual(
            "A collection 'Holiday Italy' already exists in 2023.",
            CollectionNameConflict.ExistingCollectionMessage("Holiday Italy", 2023));
    }
}
