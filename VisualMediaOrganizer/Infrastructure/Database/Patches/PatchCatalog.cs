using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database.Patches;

/// <summary>All DB patches in order, numbered from 0 without gaps.</summary>
public static class PatchCatalog
{
    public static List<IDatabasePatch> All() =>
    [
        new Patch0000_JobsSelection(),
        new Patch0001_Collection(),
        new Patch0002_Tags(),
        new Patch0003_MediaItem(),
        new Patch0004_IrrelevantItem(),
        new Patch0005_Staging(),
    ];
}
