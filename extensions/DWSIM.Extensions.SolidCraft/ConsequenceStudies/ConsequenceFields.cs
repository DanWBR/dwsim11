using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using DWSIM.ConsequenceStudies.Storage;
using DWSIM.Interfaces;
using Newtonsoft.Json.Linq;

namespace DWSIM.Extensions.SolidCraft.ConsequenceStudies
{
    /// <summary>
    /// The large fields of the Consequence Studies (CFD cases, concentration and wind fields, geometry files) live in a
    /// folder next to the simulation file, named after it (<c>plant.dwxmz</c> keeps them in <c>plant.consequence</c>);
    /// the study in the flowsheet points at them with relative paths (<c>fields://simulations/&lt;id&gt;</c>) and a
    /// manifest lists them. DWSIM copies them there when it writes the simulation file, and resolves them when the window
    /// opens the study. C# 7.3, because the classic edition builds SolidCraft too.
    /// </summary>
    public static class ConsequenceFields
    {
        /// <summary>The key of the manifest in the flowsheet's extra properties (JSON).</summary>
        public const string ManifestKey = "ConsequenceStudies.Fields";

        /// <summary>The scheme of a path relative to the fields folder.</summary>
        public const string Scheme = "fields://";

        /// <summary>What the name of the simulation file gets to name its fields folder.</summary>
        public const string FolderSuffix = ".consequence";

        /// <summary>The subfolders of the fields folder that DWSIM owns; anything else in the folder is left alone.</summary>
        static readonly string[] Kinds = { "simulations", "windfields", "legacy", "geometry" };

        static readonly object hookLock = new object();
        static bool hooked;

        /// <summary>The paths a save moved, by "kind/id" (geometry: by decoration id), in full paths; DWSIM sends them to an open window.</summary>
        public static event Action<IFlowsheet, JObject> Moved;

        /// <summary>Copies the fields of every flowsheet that DWSIM writes to a simulation file from now on. Called once by the extension.</summary>
        public static void Hook()
        {
            lock (hookLock)
            {
                if (hooked) return;
                DWSIM.SharedClasses.FlowsheetFileEvents.Saving += OnSaving;
                hooked = true;
            }
        }

        static void OnSaving(IFlowsheet fs, string path)
        {
            if (ConsequenceLink.StoredProject(fs) == null) return;
            var moved = Sync(fs, path);
            if (moved != null && moved.Count > 0) Moved?.Invoke(fs, moved);
        }

        /// <summary>The fields folder of a simulation file.</summary>
        public static string FolderFor(string simulationPath)
        {
            if (string.IsNullOrEmpty(simulationPath)) return null;
            var dir = Path.GetDirectoryName(Path.GetFullPath(simulationPath)) ?? "";
            return Path.Combine(dir, Path.GetFileNameWithoutExtension(simulationPath) + FolderSuffix);
        }

        /// <summary>The path of the simulation file of a flowsheet, or null when it wasn't saved.</summary>
        public static string SimulationPath(IFlowsheet fs)
        {
            string p = null;
            try { p = fs?.FilePath; } catch { }
            if (string.IsNullOrEmpty(p)) try { p = fs?.FlowsheetOptions?.FilePath; } catch { }
            return string.IsNullOrEmpty(p) ? null : p;
        }

        /// <summary>
        /// Copies the fields of the study kept in the flowsheet into the folder of <paramref name="simulationPath"/>,
        /// points the study at them with relative paths, removes from the folder what the study doesn't use any more,
        /// and writes the manifest. Returns the full paths that moved, by "kind/id"; null when the flowsheet doesn't have
        /// a study.
        /// </summary>
        public static JObject Sync(IFlowsheet fs, string simulationPath)
        {
            var xml = ConsequenceLink.StoredProject(fs);
            var folder = FolderFor(simulationPath);
            if (string.IsNullOrEmpty(xml) || folder == null) return null;
            var doc = XDocument.Parse(xml);
            var oldFolder = ManifestFolder(fs);
            var moved = new JObject();
            var entries = new JArray();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "Simulation" || e.Name.LocalName == "WindFieldScenario").ToList())
            {
                var a = el.Attribute("CasePath");
                var id = (string)el.Attribute("Id");
                if (a == null || string.IsNullOrEmpty(a.Value) || string.IsNullOrEmpty(id)) continue;
                string kind = el.Name.LocalName == "WindFieldScenario" ? "windfields"
                    : el.Parent?.Name.LocalName == "CfdSimulations" ? "legacy" : "simulations";
                string rel = kind + "/" + Safe(id);
                string dest = Path.Combine(folder, kind, Safe(id));
                string source = Source(a.Value, folder, oldFolder);
                if (source == null || !Directory.Exists(source)) continue;
                bool fullCase = string.Equals((string)el.Attribute("EmbedMode"), "FullCase", StringComparison.OrdinalIgnoreCase);
                if (!SamePath(source, dest))
                {
                    // a case the tool wrote is copied by its selection; a folder from another fields folder, as it is
                    var files = a.Value.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) || IsInside(source, oldFolder)
                        ? Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
                        : FieldFiles.CaseFiles(source, fullCase);
                    CopyInto(source, files, dest);
                    moved[rel] = dest;
                }
                a.Value = Scheme + rel;
                used.Add(rel);
                entries.Add(Entry(kind, id, (string)el.Attribute("Name"), rel, dest));
            }

            foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "Decoration").ToList())
            {
                var id = (string)el.Attribute("Id");
                if (string.IsNullOrEmpty(id)) continue;
                string rel = "geometry/" + Safe(id);
                string dest = Path.Combine(folder, "geometry", Safe(id));
                bool any = false;
                foreach (var name in new[] { "FilePath", "TexturePath" })
                {
                    var a = el.Attribute(name);
                    if (a == null || string.IsNullOrEmpty(a.Value)) continue;
                    string source = Source(a.Value, folder, oldFolder);
                    if (source == null || !File.Exists(source) || IsPlantExport(source)) continue;
                    string file = Path.GetFileName(source);
                    string target = Path.Combine(dest, file);
                    if (!SamePath(source, target))
                    {
                        string srcDir = Path.GetDirectoryName(source) ?? "";
                        var files = new List<string> { source };
                        files.AddRange(FieldFiles.CompanionFiles(source).Select(r => Path.Combine(srcDir, r)));
                        CopyInto(srcDir, files, dest);
                        moved[rel + "/" + name] = target;
                    }
                    a.Value = Scheme + rel + "/" + file;
                    any = true;
                }
                if (!any) continue;
                used.Add(rel);
                entries.Add(Entry("geometry", id, (string)el.Attribute("Name"), rel, dest));
            }

            RemoveUnused(folder, used);
            var extra = (IDictionary<string, object>)fs.ExtraProperties;
            extra[ConsequenceLink.StorageKey] = doc.ToString(SaveOptions.DisableFormatting);
            extra[ManifestKey] = new JObject { ["version"] = 1, ["folder"] = folder, ["entries"] = entries }.ToString(Newtonsoft.Json.Formatting.None);
            return moved;
        }

        /// <summary>
        /// The study kept in the flowsheet with every field path made full: a relative path resolves against the folder of
        /// the simulation file, or against the folder the manifest recorded when that one isn't there (a copy saved under
        /// another name). <paramref name="missing"/> lists the items whose fields aren't found.
        /// </summary>
        public static string Resolve(IFlowsheet fs, out JArray missing, out string folder)
        {
            missing = new JArray();
            var xml = ConsequenceLink.StoredProject(fs);
            var own = FolderFor(SimulationPath(fs));
            var recorded = ManifestFolder(fs);
            folder = own != null && Directory.Exists(own) ? own : recorded != null && Directory.Exists(recorded) ? recorded : own ?? recorded;
            if (string.IsNullOrEmpty(xml)) return xml;
            var doc = XDocument.Parse(xml);
            foreach (var el in doc.Descendants())
            {
                string local = el.Name.LocalName;
                string[] attrs = local == "Simulation" || local == "WindFieldScenario" ? new[] { "CasePath" }
                    : local == "Decoration" ? new[] { "FilePath", "TexturePath" } : null;
                if (attrs == null) continue;
                foreach (var name in attrs)
                {
                    var a = el.Attribute(name);
                    if (a == null || string.IsNullOrEmpty(a.Value)) continue;
                    bool relative = a.Value.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase);
                    if (!relative && !Path.IsPathRooted(a.Value)) continue; // primitive: and built-in assets
                    string full = relative ? (folder == null ? null : Full(folder, a.Value)) : a.Value;
                    bool found = full != null && (name == "CasePath" ? Directory.Exists(full) : File.Exists(full));
                    if (full != null) a.Value = full;
                    if (!found && (relative || name == "CasePath"))
                        missing.Add(new JObject { ["kind"] = local, ["id"] = (string)el.Attribute("Id"), ["name"] = (string)el.Attribute("Name"), ["path"] = full });
                }
            }
            return doc.ToString(SaveOptions.DisableFormatting);
        }

        /// <summary>The folder the manifest recorded at the last save, or null.</summary>
        static string ManifestFolder(IFlowsheet fs)
        {
            object value;
            var extra = (IDictionary<string, object>)fs.ExtraProperties;
            if (!extra.TryGetValue(ManifestKey, out value) || !(value is string json) || json.Length == 0) return null;
            try { return (string)JObject.Parse(json)["folder"]; } catch { return null; }
        }

        /// <summary>The full path of a field: a relative one under the folder that holds it now, else the recorded one.</summary>
        static string Source(string value, string folder, string oldFolder)
        {
            if (!value.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)) return Path.IsPathRooted(value) ? value : null;
            if (oldFolder != null)
            {
                var p = Full(oldFolder, value);
                if (Directory.Exists(p) || File.Exists(p)) return p;
            }
            return Full(folder, value);
        }

        static string Full(string folder, string value)
        {
            var rel = value.Substring(Scheme.Length).TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
            return Path.Combine(folder, rel);
        }

        /// <summary>Copies files under <paramref name="root"/> into <paramref name="dest"/> at their relative paths, replacing what was there.</summary>
        static void CopyInto(string root, IEnumerable<string> files, string dest)
        {
            var list = files.ToList();
            if (Directory.Exists(dest)) Directory.Delete(dest, true);
            Directory.CreateDirectory(dest);
            foreach (var f in list)
            {
                string target = Path.Combine(dest, FieldFiles.Relative(root, f));
                Directory.CreateDirectory(Path.GetDirectoryName(target) ?? dest);
                File.Copy(f, target, true);
            }
        }

        static void RemoveUnused(string folder, HashSet<string> used)
        {
            foreach (var kind in Kinds)
            {
                var dir = Path.Combine(folder, kind);
                if (!Directory.Exists(dir)) continue;
                foreach (var sub in Directory.GetDirectories(dir))
                    if (!used.Contains(kind + "/" + Path.GetFileName(sub)))
                        try { Directory.Delete(sub, true); } catch { }
                if (!Directory.EnumerateFileSystemEntries(dir).Any()) try { Directory.Delete(dir); } catch { }
            }
        }

        static JObject Entry(string kind, string id, string name, string rel, string dest)
        {
            long bytes = 0; int count = 0;
            if (Directory.Exists(dest))
                foreach (var f in Directory.EnumerateFiles(dest, "*", SearchOption.AllDirectories)) { bytes += new FileInfo(f).Length; count++; }
            return new JObject { ["kind"] = kind, ["id"] = id, ["name"] = name ?? "", ["path"] = rel, ["files"] = count, ["bytes"] = bytes };
        }

        /// <summary>The plant that DWSIM 3D exports for the study; the window exports it again when it opens, so it stays out of the folder.</summary>
        static bool IsPlantExport(string path) => IsInside(path, ConsequenceLink.PlantExportRoot);

        static bool IsInside(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
            try
            {
                var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return Path.GetFullPath(path).StartsWith(r, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        /// <summary>An id as a folder name.</summary>
        static string Safe(string id)
        {
            var bad = Path.GetInvalidFileNameChars();
            return new string(id.Select(c => bad.Contains(c) ? '_' : c).ToArray());
        }
    }
}
