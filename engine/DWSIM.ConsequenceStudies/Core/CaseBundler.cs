using System.Collections.Generic;
using DWSIM.ConsequenceStudies.Models;

namespace DWSIM.ConsequenceStudies.Core
{
    /// <summary>
    /// Decides which files of an OpenFOAM case to copy into a .dsproj bundle.
    /// Two policies: <see cref="BundleEmbedMode.ResultsOnly"/> (small, replay-only)
    /// and <see cref="BundleEmbedMode.FullCase"/> (re-runnable, large).
    /// </summary>
    public static class CaseBundler
    {
        /// <summary>
        /// Enumerates absolute file paths to include from <paramref name="caseRoot"/> for
        /// the given embed mode. Returned paths preserve the directory structure under caseRoot.
        /// </summary>
        public static IEnumerable<string> EnumerateFilesToBundle(string caseRoot, BundleEmbedMode mode)
            => Storage.FieldFiles.CaseFiles(caseRoot, mode == BundleEmbedMode.FullCase);
    }
}
