using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace DWSIM.ConsequenceStudies.Storage
{
    /// <summary>
    /// Which files of a result or geometry the Consequence Studies keep when they copy it: the files of a CFD case that
    /// replay its results (or the whole case), and the files an OBJ model needs beside it. The same source is compiled
    /// into DWSIM (SolidCraft, which keeps the fields next to the simulation file) and into the tool's engine (which packs
    /// them into a .dsproj), so both keep the same files. C# 7.3, because the classic edition builds SolidCraft too.
    /// </summary>
    internal static class FieldFiles
    {
        /// <summary>
        /// The files of a case folder, in full paths: a flat folder of .bin snapshots (what NativeRans and the other
        /// extender solvers write) keeps its .bin files; an OpenFOAM case keeps what replays its results (the meshing
        /// and control dictionaries, 0/, the mesh, the time folders and small post-processing files), or the whole case
        /// without the processor and dynamic-code folders when <paramref name="fullCase"/> is set.
        /// </summary>
        public static IEnumerable<string> CaseFiles(string caseRoot, bool fullCase)
        {
            if (string.IsNullOrEmpty(caseRoot) || !Directory.Exists(caseRoot)) yield break;

            string windBin = Path.Combine(caseRoot, "windfield.bin");
            if (File.Exists(windBin)) { yield return windBin; yield break; }

            if (!File.Exists(Path.Combine(caseRoot, "system", "controlDict")))
            {
                var bins = Directory.EnumerateFiles(caseRoot, "*.bin", SearchOption.TopDirectoryOnly).ToList();
                if (bins.Count > 0)
                {
                    foreach (var f in bins) yield return f;
                    yield break;
                }
            }

            if (fullCase)
            {
                foreach (var f in Directory.EnumerateFiles(caseRoot, "*", SearchOption.AllDirectories))
                    if (!ExcludedFromFullCase(Relative(caseRoot, f))) yield return f;
                yield break;
            }

            foreach (var name in new[] { "blockMeshDict", "controlDict" })
            {
                string dict = Path.Combine(caseRoot, "system", name);
                if (File.Exists(dict)) yield return dict;
            }

            string zero = Path.Combine(caseRoot, "0");
            if (Directory.Exists(zero))
                foreach (var f in Directory.EnumerateFiles(zero, "*", SearchOption.TopDirectoryOnly)) yield return f;

            string polyMesh = Path.Combine(caseRoot, "constant", "polyMesh");
            if (Directory.Exists(polyMesh))
                foreach (var f in Directory.EnumerateFiles(polyMesh, "*", SearchOption.TopDirectoryOnly))
                    if (new FileInfo(f).Length <= 50L * 1024 * 1024) yield return f;

            foreach (var dir in Directory.EnumerateDirectories(caseRoot))
            {
                string name = Path.GetFileName(dir);
                if (name == "0" || !IsTimeFolder(name)) continue;
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly)) yield return f;
            }

            string post = Path.Combine(caseRoot, "postProcessing");
            if (Directory.Exists(post))
                foreach (var f in Directory.EnumerateFiles(post, "*", SearchOption.AllDirectories))
                    if (new FileInfo(f).Length <= 5L * 1024 * 1024) yield return f;
        }

        /// <summary>Statements in a .mtl that name a texture file.</summary>
        static readonly string[] MtlTextureStatements =
        {
            "map_Kd", "map_Ka", "map_Ks", "map_Ke", "map_Ns", "map_d", "map_bump", "map_Pr",
            "map_Pm", "map_Ps", "bump", "disp", "decal", "refl", "norm"
        };

        /// <summary>
        /// The files a model needs beside it, as paths relative to the model's folder: an OBJ's material libraries and
        /// the textures they name. A reference that is absolute or climbs out of the model's folder is left out.
        /// </summary>
        public static List<string> CompanionFiles(string modelPath)
        {
            var list = new List<string>();
            if (!string.Equals(Path.GetExtension(modelPath), ".obj", StringComparison.OrdinalIgnoreCase)) return list;
            string dir = Path.GetDirectoryName(Path.GetFullPath(modelPath)) ?? "";
            foreach (string library in ReferencedFiles(modelPath, dir, new[] { "mtllib" }))
            {
                if (!Inside(dir, library)) continue;
                list.Add(library);
                string libraryPath = Path.Combine(dir, library);
                string libraryDir = Path.GetDirectoryName(libraryPath) ?? dir;
                string libraryRel = Path.GetDirectoryName(library) ?? "";
                foreach (string texture in ReferencedFiles(libraryPath, libraryDir, MtlTextureStatements))
                {
                    string rel = Path.Combine(libraryRel, texture);
                    if (Inside(dir, rel) && !list.Contains(rel, StringComparer.OrdinalIgnoreCase)) list.Add(rel);
                }
            }
            return list;
        }

        /// <summary>Whether <paramref name="relative"/> stays inside <paramref name="baseDir"/> and names a file there.</summary>
        static bool Inside(string baseDir, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative)) return false;
            string root = Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(baseDir, relative));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full);
        }

        /// <summary>
        /// Files a text model or material file names after one of <paramref name="statements"/>: the rest of the line when
        /// that is a file (names may hold spaces), otherwise its last token (texture statements put options before it).
        /// </summary>
        static IEnumerable<string> ReferencedFiles(string path, string baseDir, string[] statements)
        {
            var found = new List<string>();
            if (!File.Exists(path)) return found;
            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                foreach (string statement in statements)
                {
                    if (!line.StartsWith(statement, StringComparison.Ordinal)) continue;
                    if (line.Length == statement.Length || !char.IsWhiteSpace(line[statement.Length])) continue;
                    string rest = line.Substring(statement.Length).Trim();
                    string last = rest.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
                    string name = File.Exists(Path.Combine(baseDir, rest)) ? rest : last;
                    if (name.Length > 0 && !found.Contains(name, StringComparer.OrdinalIgnoreCase)) found.Add(name);
                    break;
                }
            }
            return found;
        }

        static bool ExcludedFromFullCase(string relative)
        {
            var norm = relative.Replace('\\', '/');
            return norm.StartsWith("processor", StringComparison.OrdinalIgnoreCase)
                || norm.StartsWith("dynamicCode/", StringComparison.OrdinalIgnoreCase)
                || norm.Equals("dynamicCode", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsTimeFolder(string name)
        {
            double t;
            return !string.IsNullOrEmpty(name) && double.TryParse(name, NumberStyles.Float, CultureInfo.InvariantCulture, out t);
        }

        /// <summary>The path of <paramref name="file"/> relative to <paramref name="root"/>.</summary>
        public static string Relative(string root, string file)
        {
            var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            var f = Path.GetFullPath(file);
            return f.StartsWith(r, StringComparison.OrdinalIgnoreCase)
                ? f.Substring(r.Length).TrimStart(Path.DirectorySeparatorChar)
                : Path.GetFileName(file);
        }
    }
}
