using Apollo.Core.DataObjects;
using Apollo.Core.Exceptions;
using Apollo.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace Apollo.Core
{
    public class DatabaseInitializer
    {
        private readonly IDatabaseAccessor _databaseAccessor;
        private readonly IPatchInfoRepository _patchInfoRepository;
        private readonly ILogger _logger;

        public DatabaseInitializer(IDatabaseAccessor databaseAccessor, IPatchInfoRepository patchInfoRepository, ILogger logger)
        {
            _databaseAccessor = databaseAccessor;
            _patchInfoRepository = patchInfoRepository;
            _logger = logger;
        }

        /// <param name="patches">All patches, ordered and numbered from 0 without gaps.</param>
        /// <param name="oneTimeSetup">Optional callback that runs before the patches, e.g. for pragmas that must run outside a transaction.</param>
        public void Run(List<IDatabasePatch> patches, Action<IDatabaseAccessor>? oneTimeSetup = null)
        {
            EnsureAllPatchesAreInOrderWithoutGap(patches);

            if (oneTimeSetup != null)
            {
                _logger.LogInformation("Running one-time database setup");
                oneTimeSetup(_databaseAccessor);
            }

            var installedPatches = RetrieveInstalledPatchesFromDatabase();

            if (installedPatches == null)
            {
                throw new DatabaseInitializationException("Could not retrieve installed patches from database. Application will shutdown.");
            }

            if (!ValidateInstalledPatches(installedPatches))
            {
                throw new DatabaseInitializationException("Installed patches are not okay - application will shutdown.");
            }

            if (installedPatches.Count > patches.Count)
            {
                throw new DatabaseInitializationException("Unknown patch found in database. The application may be outdated!");
            }

            if (!InstallAllMissingPatches(patches, installedPatches.ToDictionary(p => p.PatchNumber)))
            {
                throw new DatabaseInitializationException("A patch couldn't be installed. The application will shutdown!");
            }
        }

        private static void EnsureAllPatchesAreInOrderWithoutGap(List<IDatabasePatch> patches)
        {
            var currentVersion = 0;
            foreach (var patch in patches)
            {
                var comment = patch.PatchMetaInfo.Comment;
                var patchVersion = patch.PatchMetaInfo.PatchNumber;

                if (patchVersion != currentVersion)
                {
                    throw new DatabaseInitializationException($"The patch {comment} with version {patchVersion} has an unexpected version. Check for gaps, double versions or a wrong order of patches.");
                }

                currentVersion++;
            }
        }

        private bool ValidateInstalledPatches(List<PatchInstallationInfo> installedPatches)
        {
            for (var i = 0; i < installedPatches.Count; i++)
            {
                var patch = installedPatches[i];
                _logger.LogDebug("Found patch [{Patch}]", patch);

                if (patch.PatchNumber != i)
                {
                    _logger.LogError("Expected patch number {Expected}. Either the patches didn't start at zero or there is a version hole.", i);
                    return false;
                }
            }

            return true;
        }

        private List<PatchInstallationInfo>? RetrieveInstalledPatchesFromDatabase()
        {
            try
            {
                return _databaseAccessor.ExecuteInTransaction(_patchInfoRepository.GetOrderedPatchInstallationInfos);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Could not read the installed patches");
            }

            return null;
        }

        private bool InstallAllMissingPatches(List<IDatabasePatch> patches, Dictionary<int, PatchInstallationInfo> installedPatchByVersion)
        {
            foreach (var patch in patches)
            {
                var currentPatchNumber = patch.PatchMetaInfo.PatchNumber;
                if (installedPatchByVersion.ContainsKey(currentPatchNumber))
                {
                    _logger.LogDebug("Patch {PatchNumber} is already installed.", currentPatchNumber);
                    continue;
                }

                var success = InstallPatch(patch);
                if (!success)
                {
                    _logger.LogError("Could not install patch {PatchNumber}.", currentPatchNumber);
                    return false;
                }
            }

            return true;
        }

        private bool InstallPatch(IDatabasePatch patch)
        {
            try
            {
                _logger.LogInformation("Installing patch [{PatchType}]", patch.GetType().FullName);
                _databaseAccessor.ExecuteInTransaction(withinTransactionExecutor =>
                {
                    patch.Execute(withinTransactionExecutor);
                    _patchInfoRepository.RegisterPatchInstallation(withinTransactionExecutor, patch.PatchMetaInfo);
                });

                _logger.LogInformation("Successfully installed patch {PatchNumber}", patch.PatchMetaInfo.PatchNumber);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Installing patch {PatchNumber} failed", patch.PatchMetaInfo.PatchNumber);
                return false;
            }

            return true;
        }
    }
}
