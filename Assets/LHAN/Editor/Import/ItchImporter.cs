using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using LHAN.EditorTools;
using TMPro;
using UnityEditor;
using UnityEngine.TextCore.LowLevel;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LHAN.EditorTools
{
    public static class ItchImporter
    {
        public const string ManifestPath = "Assets/LHAN/Editor/Import/ImportManifest.json";
        private const string StatePath = "Library/LHANImportState.json";
        private const string FfmpegPath = "/opt/homebrew/bin/ffmpeg";

        [Serializable]
        public sealed class Manifest
        {
            public string sourceRoot = "Library/LHANSourcePacks";
            public ImportGroup[] groups = Array.Empty<ImportGroup>();
            public ImportItem[] items = Array.Empty<ImportItem>();
        }

        [Serializable]
        public sealed class ImportGroup
        {
            public string zip;
            public string entryPrefix;
            public string dest;
            public string kind;
            public string sharedMaterial;
            public string atlasTexture;
            public string[] files = Array.Empty<string>();
        }

        [Serializable]
        public sealed class ImportItem
        {
            public string file;
            public string zip;
            public string entry;
            public string entrySuffix;
            public string dest;
            public string rename;
            public string kind;
            public string generatedAssetPath;
            public string sharedMaterial;
            public string sourceSpriteName;
            public bool hasSingleBorder;
            public float singleBorderLeft;
            public float singleBorderBottom;
            public float singleBorderRight;
            public float singleBorderTop;
            public SpriteSlice[] slices = Array.Empty<SpriteSlice>();
            public SpriteRegion[] regions = Array.Empty<SpriteRegion>();
            public string[] aliases = Array.Empty<string>();
        }

        [Serializable]
        public sealed class SpriteSlice
        {
            public string name;
            public float x;
            public float y;
            public float width;
            public float height;
            public float left;
            public float bottom;
            public float right;
            public float top;
        }

        [Serializable]
        public sealed class SpriteRegion
        {
            public string namePattern;
            public int count;
            public int columns = 1;
            public float x;
            public float y;
            public float width;
            public float height;
            public float stepX;
            public float stepY;
            public float left;
            public float bottom;
            public float right;
            public float top;
        }

        [Serializable]
        private sealed class State
        {
            public StateRow[] rows = Array.Empty<StateRow>();
        }

        [Serializable]
        private sealed class StateRow
        {
            public string destination;
            public long sourceLength;
            public long sourceTicks;
            public long destinationLength;
        }

        private struct SourceStamp
        {
            public long Length;
            public long Ticks;
            public long DestinationLength;

            public SourceStamp(long length, long ticks, long destinationLength = -1)
            {
                Length = length;
                Ticks = ticks;
                DestinationLength = destinationLength;
            }
        }

        [MenuItem("LHAN/Assets/Import From itch-assets")]
        public static void Import()
        {
            string summary = RunImport(out ImportReport report);
            if (report.Errors.Count > 0)
                EditorUtility.DisplayDialog("LHAN asset import", summary + "\n\n" + string.Join("\n", report.Errors.Take(12)), "OK");
            else
                EditorUtility.DisplayDialog("LHAN asset import", summary, "OK");
        }

        /// <summary>Same as Import, but without the modal dialog (for scripted runs).</summary>
        public static void ImportSilent()
        {
            RunImport(out _);
        }

        private static string RunImport(out ImportReport report)
        {
            report = new ImportReport();
            try
            {
                Manifest manifest = LoadManifest();
                Dictionary<string, SourceStamp> state = LoadState();
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                EnsureSharedMaterialAssets(manifest, projectRoot);
                string sourceRoot = ResolveProjectPath(projectRoot, manifest.sourceRoot);
                var zipGroups = Expand(manifest)
                    .Where(item => !string.IsNullOrWhiteSpace(item.zip))
                    .GroupBy(item => item.zip, StringComparer.OrdinalIgnoreCase);

                foreach (IGrouping<string, ImportItem> group in zipGroups)
                {
                    try
                    {
                        ImportZipGroup(group.Key, group, sourceRoot, projectRoot, state, report);
                    }
                    catch (Exception exception)
                    {
                        foreach (ImportItem item in group)
                            Fail(report, item.dest, exception.Message);
                    }
                }

                foreach (ImportItem item in Expand(manifest).Where(item => !string.IsNullOrWhiteSpace(item.file)))
                    ImportLooseFile(item, sourceRoot, projectRoot, state, report);

                SaveState(state, projectRoot);
                AssetDatabase.Refresh();
                if (EnsureSharedMaterials(manifest, projectRoot, report))
                    ReimportModels(manifest, projectRoot);
                LHANImportPostprocessor.AssignSharedKnightAvatar();
                GenerateFontAssets(manifest, projectRoot, report);
                CreateSpriteAliases(manifest, projectRoot, report);
                AssetDatabase.SaveAssets();
            }
            catch (Exception exception)
            {
                report.Failed++;
                report.Errors.Add(exception.Message);
                Debug.LogException(exception);
            }

            string summary = $"Imported {report.Imported} files ({report.Failed} failed); skipped {report.Skipped} unchanged.";
            Debug.Log("[LHAN] " + summary);
            return summary;
        }

        public static Manifest LoadManifest()
        {
            string absolute = Path.GetFullPath(ManifestPath);
            if (!File.Exists(absolute))
                throw new FileNotFoundException("LHAN import manifest was not found.", absolute);

            string json = File.ReadAllText(absolute);
            Manifest manifest = JsonUtility.FromJson<Manifest>(json);
            if (manifest == null)
                throw new InvalidDataException("LHAN import manifest is not valid JSON.");
            manifest.groups ??= Array.Empty<ImportGroup>();
            manifest.items ??= Array.Empty<ImportItem>();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            foreach (ImportItem item in Expand(manifest))
            {
                ValidateItem(item);
                if (!string.IsNullOrWhiteSpace(item.generatedAssetPath))
                    ValidateDestination(projectRoot, ResolveProjectPath(projectRoot, item.generatedAssetPath));
            }
            foreach (ImportGroup group in manifest.groups)
            {
                if (!string.IsNullOrWhiteSpace(group.sharedMaterial))
                    ValidateDestination(projectRoot, ResolveProjectPath(projectRoot, group.sharedMaterial));
            }
            return manifest;
        }

        public static ImportItem FindManifestItem(string assetPath)
        {
            string normalized = assetPath.Replace('\\', '/');
            Manifest manifest = LoadManifest();
            return Expand(manifest).FirstOrDefault(item =>
                string.Equals(item.dest.Replace('\\', '/'), normalized, StringComparison.OrdinalIgnoreCase));
        }

        public static SpriteSlice[] GetSpriteSlices(ImportItem item)
        {
            var slices = new List<SpriteSlice>(item?.slices ?? Array.Empty<SpriteSlice>());
            foreach (SpriteRegion region in item?.regions ?? Array.Empty<SpriteRegion>())
            {
                if (region == null || string.IsNullOrEmpty(region.namePattern) || region.count < 1 ||
                    region.width <= 0 || region.height <= 0)
                    continue;
                int columns = Math.Max(1, region.columns);

                for (int i = 0; i < region.count; i++)
                {
                    int column = i % columns;
                    int row = i / columns;
                    slices.Add(new SpriteSlice
                    {
                        name = region.namePattern.Replace("{i}", i.ToString()),
                        x = region.x + column * region.stepX,
                        y = region.y + row * region.stepY,
                        width = region.width,
                        height = region.height,
                        left = region.left,
                        bottom = region.bottom,
                        right = region.right,
                        top = region.top
                    });
                }
            }
            return slices.ToArray();
        }

        public static bool CopyFileIfChanged(string source, string destination)
        {
            if (!File.Exists(source))
                throw new FileNotFoundException("Import source file was not found.", source);

            var sourceInfo = new FileInfo(source);
            if (File.Exists(destination))
            {
                var destinationInfo = new FileInfo(destination);
                if (destinationInfo.Length == sourceInfo.Length &&
                    destinationInfo.LastWriteTimeUtc.Ticks == sourceInfo.LastWriteTimeUtc.Ticks)
                    return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(source, destination, true);
            File.SetLastWriteTimeUtc(destination, sourceInfo.LastWriteTimeUtc);
            return true;
        }

        private static void ImportZipGroup(
            string zipName,
            IEnumerable<ImportItem> items,
            string sourceRoot,
            string projectRoot,
            Dictionary<string, SourceStamp> state,
            ImportReport report)
        {
            string zipPath = ResolveArchivePath(sourceRoot, zipName);
            if (!File.Exists(zipPath))
            {
                foreach (ImportItem item in items)
                    Fail(report, item.dest, "Source archive is missing: " + zipPath);
                return;
            }

            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ImportItem item in items)
                {
                    try
                    {
                        ZipArchiveEntry entry = FindEntry(archive, item);
                        if (entry == null)
                        {
                            Fail(report, item.dest, "Archive entry was not found: " + (item.entry ?? item.entrySuffix));
                            continue;
                        }

                        string destination = ResolveDestination(projectRoot, item);
                        var stamp = new SourceStamp(entry.Length, entry.LastWriteTime.UtcDateTime.Ticks);
                        if (IsUnchanged(destination, stamp, state))
                        {
                            report.Skipped++;
                            continue;
                        }

                        if (item.kind == "music")
                        {
                            using (Stream input = entry.Open())
                                ConvertMusic(input, destination);
                        }
                        else
                        {
                            using (Stream input = entry.Open())
                            using (var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
                                input.CopyTo(output);
                        }

                        state[destination] = WithDestinationLength(destination, stamp);
                        report.Imported++;
                        report.ImportedPaths.Add(destination);
                    }
                    catch (Exception exception)
                    {
                        Fail(report, item.dest, exception.Message);
                    }
                }
            }
        }

        private static void ImportLooseFile(
            ImportItem item,
            string sourceRoot,
            string projectRoot,
            Dictionary<string, SourceStamp> state,
            ImportReport report)
        {
            string source = ResolveProjectPath(sourceRoot, item.file);
            if (!File.Exists(source))
            {
                Fail(report, item.dest, "Source file is missing: " + source);
                return;
            }

            string destination = ResolveDestination(projectRoot, item);
            var sourceInfo = new FileInfo(source);
            var stamp = new SourceStamp(sourceInfo.Length, sourceInfo.LastWriteTimeUtc.Ticks);
            try
            {
                if (IsUnchanged(destination, stamp, state))
                {
                    report.Skipped++;
                    return;
                }

                if (item.kind == "music")
                {
                    using (var input = File.OpenRead(source))
                        ConvertMusic(input, destination);
                }
                else
                {
                    CopyFileIfChanged(source, destination);
                }

                state[destination] = WithDestinationLength(destination, stamp);
                report.Imported++;
                report.ImportedPaths.Add(destination);
            }
            catch (Exception exception)
            {
                Fail(report, item.dest, exception.Message);
            }
        }

        private static void ConvertMusic(Stream source, string destination)
        {
            string ffmpeg = File.Exists(FfmpegPath) ? FfmpegPath : FindExecutable("ffmpeg");
            if (string.IsNullOrEmpty(ffmpeg))
                throw new FileNotFoundException("Install ffmpeg: brew install ffmpeg");

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            string inputPath = Path.Combine(Path.GetDirectoryName(destination), Path.GetFileNameWithoutExtension(destination) + ".lhan-input.wav");
            string outputPath = Path.Combine(Path.GetDirectoryName(destination), Path.GetFileNameWithoutExtension(destination) + ".lhan-output.ogg");
            try
            {
                using (var input = new FileStream(inputPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    source.CopyTo(input);

                string encoderArgs = HasLibvorbis(ffmpeg)
                    ? " -c:a libvorbis -q:a 5 -ar 44100 "
                    : " -ac 2 -c:a vorbis -strict -2 -b:a 160k -ar 44100 ";
                var startInfo = new ProcessStartInfo
                {
                    FileName = ffmpeg,
                    Arguments = "-y -hide_banner -loglevel error -i " + Quote(inputPath) +
                                encoderArgs + Quote(outputPath),
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                var error = new StringBuilder();
                using (var process = new Process { StartInfo = startInfo })
                {
                    process.ErrorDataReceived += (_, args) =>
                    {
                        if (args.Data != null)
                            error.AppendLine(args.Data);
                    };
                    process.Start();
                    process.BeginErrorReadLine();
                    process.WaitForExit();
                    if (process.ExitCode != 0 || !File.Exists(outputPath))
                        throw new InvalidOperationException("ffmpeg could not convert the music file: " + error);
                }

                if (File.Exists(destination))
                    File.Delete(destination);
                File.Move(outputPath, destination);
            }
            finally
            {
                if (File.Exists(inputPath))
                    File.Delete(inputPath);
                if (File.Exists(outputPath))
                    File.Delete(outputPath);
            }
        }

        private static bool? hasLibvorbis;

        private static bool HasLibvorbis(string ffmpeg)
        {
            if (hasLibvorbis.HasValue)
                return hasLibvorbis.Value;
            bool found = false;
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = ffmpeg,
                    Arguments = "-hide_banner -encoders",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (var process = new Process { StartInfo = startInfo })
                {
                    process.Start();
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    found = output.IndexOf("libvorbis", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                found = false;
            }
            hasLibvorbis = found;
            return found;
        }

        private static string FindExecutable(string executable)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (string directory in path.Split(Path.PathSeparator))
            {
                string candidate = Path.Combine(directory, executable);
                if (File.Exists(candidate))
                    return candidate;
            }
            return null;
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private static IEnumerable<ImportItem> Expand(Manifest manifest)
        {
            foreach (ImportItem item in manifest.items ?? Array.Empty<ImportItem>())
                yield return item;

            foreach (ImportGroup group in manifest.groups ?? Array.Empty<ImportGroup>())
            {
                foreach (string file in group.files ?? Array.Empty<string>())
                {
                    string[] paths = file.Split(new[] { '|' }, 2);
                    string sourceEntry = paths[0];
                    string destinationEntry = paths.Length == 2 ? paths[1] : sourceEntry;
                    if (group.kind == "icon")
                    {
                        string[] keyParts = sourceEntry.Split('/');
                        string iconName = keyParts[keyParts.Length - 1];
                        string resolution = iconName.EndsWith("64w", StringComparison.OrdinalIgnoreCase) ? "64w" : "64px";
                        string suffix = " " + resolution;
                        if (!iconName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) || keyParts.Length < 3)
                            throw new InvalidDataException("Icon keys must end in '64px' or '64w': " + sourceEntry);
                        sourceEntry = string.Join("/", keyParts.Take(keyParts.Length - 1).Concat(new[] { resolution, iconName + ".png" }));
                        destinationEntry = file + ".png";
                    }
                    string relativeEntry = string.IsNullOrEmpty(group.entryPrefix)
                        ? sourceEntry
                        : group.entryPrefix.TrimEnd('/') + "/" + sourceEntry.TrimStart('/');
                    yield return new ImportItem
                    {
                        zip = group.zip,
                        entry = relativeEntry,
                        dest = group.dest.TrimEnd('/') + "/" + destinationEntry.Replace('\\', '/'),
                        kind = group.kind,
                        sharedMaterial = group.sharedMaterial
                    };
                }
            }
        }

        private static bool EnsureSharedMaterials(Manifest manifest, string projectRoot, ImportReport report)
        {
            bool created = false;
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
                return false;

            var handled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ImportGroup group in manifest.groups ?? Array.Empty<ImportGroup>())
            {
                if (group.kind != "model")
                    continue;

                string[] modelFiles = (group.files ?? Array.Empty<string>())
                    .Select(file => DestinationModelName(file))
                    .Where(file => file.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
                                   file.EndsWith(".obj", StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                if (modelFiles.Length == 0)
                    continue;

                string destinationFolder = group.dest.TrimEnd('/');
                string materialPath = SharedMaterialPath(group);
                if (!handled.Add(materialPath))
                    continue;

                bool anyModelImported = modelFiles.Any(file =>
                    AssetDatabase.LoadAssetAtPath<GameObject>(destinationFolder + "/" + Path.GetFileName(file)) != null);
                if (!anyModelImported)
                    continue;

                Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    EnsureAssetFolder(Path.GetDirectoryName(materialPath).Replace('\\', '/'));
                    material = new Material(litShader) { name = Path.GetFileNameWithoutExtension(materialPath) };
                    AssetDatabase.CreateAsset(material, materialPath);
                    created = true;
                }

                string atlasPath = group.atlasTexture;
                if (string.IsNullOrWhiteSpace(atlasPath))
                {
                    atlasPath = AssetDatabase.FindAssets("t:Texture2D", new[] { destinationFolder })
                        .Select(AssetDatabase.GUIDToAssetPath)
                        .FirstOrDefault(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
                }
                Texture2D atlas = string.IsNullOrWhiteSpace(atlasPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
                if (atlas != null)
                {
                    if (material.GetTexture("_BaseMap") != atlas || material.GetTexture("_MainTex") != atlas)
                    {
                        material.SetTexture("_BaseMap", atlas);
                        material.SetTexture("_MainTex", atlas);
                        EditorUtility.SetDirty(material);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            return created;
        }

        private static string DestinationModelName(string file)
        {
            string[] paths = file.Split(new[] { '|' }, 2);
            return Path.GetFileName(paths.Length == 2 ? paths[1] : paths[0]);
        }

        private static string SharedMaterialPath(ImportGroup group)
        {
            string destinationFolder = group.dest.TrimEnd('/');
            string materialPath = string.IsNullOrWhiteSpace(group.sharedMaterial)
                ? destinationFolder + "/" + Path.GetFileName(destinationFolder) + "_Mat.mat"
                : group.sharedMaterial;
            return materialPath.Replace('\\', '/');
        }

        // Create the pack materials before models import, so OnAssignMaterialModel can return a persistent asset.
        private static void EnsureSharedMaterialAssets(Manifest manifest, string projectRoot)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
                return;
            var handled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ImportGroup group in manifest.groups ?? Array.Empty<ImportGroup>())
            {
                if (group.kind != "model" || group.files == null || group.files.Length == 0)
                    continue;
                string materialPath = SharedMaterialPath(group);
                if (!handled.Add(materialPath) || AssetDatabase.LoadAssetAtPath<Material>(materialPath) != null)
                    continue;
                EnsureAssetFolder(Path.GetDirectoryName(materialPath).Replace('\\', '/'));
                var material = new Material(litShader) { name = Path.GetFileNameWithoutExtension(materialPath) };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            AssetDatabase.SaveAssets();
        }

        private static void ReimportModels(Manifest manifest, string projectRoot)
        {
            foreach (ImportItem item in Expand(manifest))
            {
                if (item.kind != "model" ||
                    !(item.dest.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
                      item.dest.EndsWith(".obj", StringComparison.OrdinalIgnoreCase)))
                    continue;

                string absolute = ResolveDestination(projectRoot, item);
                string assetPath = ProjectRelativePath(projectRoot, absolute);
                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                importer?.SaveAndReimport();
            }
        }

        private static ZipArchiveEntry FindEntry(ZipArchive archive, ImportItem item)
        {
            if (!string.IsNullOrWhiteSpace(item.entry))
            {
                string expected = NormalizeZipPath(item.entry);
                ZipArchiveEntry exact = archive.Entries.FirstOrDefault(entry =>
                    string.Equals(NormalizeZipPath(entry.FullName), expected, StringComparison.OrdinalIgnoreCase) ||
                    NormalizeZipPath(entry.FullName).EndsWith("/" + expected, StringComparison.OrdinalIgnoreCase));
                if (exact != null || item.dest == null || item.dest.IndexOf("/Icons/", StringComparison.OrdinalIgnoreCase) < 0)
                    return exact;
                // Some icon folders use "64w" instead of "64px" for the same 64 px variant.
                string leaf = expected.Substring(expected.LastIndexOf('/') + 1);
                return archive.Entries.FirstOrDefault(entry =>
                {
                    string name = NormalizeZipPath(entry.FullName);
                    return name.EndsWith("/" + leaf, StringComparison.OrdinalIgnoreCase) &&
                           (name.IndexOf("/64px/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("/64w/", StringComparison.OrdinalIgnoreCase) >= 0);
                });
            }

            string suffix = NormalizeZipPath(item.entrySuffix);
            ZipArchiveEntry[] matches = archive.Entries.Where(entry =>
                NormalizeZipPath(entry.FullName).EndsWith(suffix, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length > 1)
                throw new InvalidDataException("Archive suffix is ambiguous: " + item.entrySuffix);
            return matches.FirstOrDefault();
        }

        private static string NormalizeZipPath(string path)
        {
            return (path ?? string.Empty).Replace('\\', '/').TrimStart('/');
        }

        private static string ResolveDestination(string projectRoot, ImportItem item)
        {
            string path = item.dest;
            if (!string.IsNullOrWhiteSpace(item.rename))
                path = Path.Combine(path, item.rename);
            string absolute = ResolveProjectPath(projectRoot, path);
            ValidateDestination(projectRoot, absolute);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            return absolute;
        }

        private static string ResolveProjectPath(string root, string path)
        {
            if (Path.IsPathRooted(path))
                return Path.GetFullPath(path);
            return Path.GetFullPath(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static string ResolveArchivePath(string sourceRoot, string archiveName)
        {
            if (archiveName.IndexOfAny(new[] { '*', '?' }) < 0)
                return ResolveProjectPath(sourceRoot, archiveName);

            string normalized = archiveName.Replace('\\', '/');
            int slash = normalized.LastIndexOf('/');
            string folder = slash < 0 ? sourceRoot : ResolveProjectPath(sourceRoot, normalized.Substring(0, slash));
            string pattern = slash < 0 ? normalized : normalized.Substring(slash + 1);
            string[] matches = Directory.Exists(folder) ? Directory.GetFiles(folder, pattern, SearchOption.TopDirectoryOnly) : Array.Empty<string>();
            if (matches.Length > 1)
                throw new InvalidDataException("Archive pattern matched multiple source files: " + archiveName);
            return matches.Length == 1 ? matches[0] : ResolveProjectPath(sourceRoot, archiveName);
        }

        private static void ValidateItem(ImportItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.dest))
                throw new InvalidDataException("Every import manifest item must define a destination.");
            bool hasFile = !string.IsNullOrWhiteSpace(item.file);
            bool hasArchiveEntry = !string.IsNullOrWhiteSpace(item.zip) &&
                                   (!string.IsNullOrWhiteSpace(item.entry) || !string.IsNullOrWhiteSpace(item.entrySuffix));
            if (hasFile == hasArchiveEntry)
                throw new InvalidDataException("Each item must define exactly one loose file or zip entry: " + item.dest);
            if (string.IsNullOrWhiteSpace(item.kind))
                item.kind = "copy";
        }

        private static void ValidateDestination(string projectRoot, string absolutePath)
        {
            string root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string destination = Path.GetFullPath(absolutePath);
            if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Import destination escapes the project folder: " + destination);

            string assetPath = destination.Substring(root.Length).Replace('\\', '/');
            if (!assetPath.StartsWith("Assets/LHAN/Imported/", StringComparison.OrdinalIgnoreCase) &&
                !assetPath.StartsWith("Assets/LHAN/Art/Icons/Weapons/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Import destination is outside approved LHAN import folders: " + assetPath);
        }

        private static bool IsUnchanged(string destination, SourceStamp stamp, Dictionary<string, SourceStamp> state)
        {
            if (!File.Exists(destination) || !state.TryGetValue(destination, out SourceStamp previous))
                return false;
            var current = new FileInfo(destination);
            return previous.Length == stamp.Length && previous.Ticks == stamp.Ticks &&
                   previous.DestinationLength >= 0 && current.Length == previous.DestinationLength;
        }

        private static SourceStamp WithDestinationLength(string destination, SourceStamp stamp)
        {
            return new SourceStamp(stamp.Length, stamp.Ticks, new FileInfo(destination).Length);
        }

        private static Dictionary<string, SourceStamp> LoadState()
        {
            string path = Path.GetFullPath(StatePath);
            var result = new Dictionary<string, SourceStamp>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path))
                return result;

            State saved = JsonUtility.FromJson<State>(File.ReadAllText(path));
            foreach (StateRow row in saved?.rows ?? Array.Empty<StateRow>())
                result[row.destination] = new SourceStamp(row.sourceLength, row.sourceTicks, row.destinationLength);
            return result;
        }

        private static void SaveState(Dictionary<string, SourceStamp> state, string projectRoot)
        {
            var saved = new State
            {
                rows = state.Select(pair => new StateRow
                {
                    destination = pair.Key,
                    sourceLength = pair.Value.Length,
                    sourceTicks = pair.Value.Ticks,
                    destinationLength = pair.Value.DestinationLength
                }).ToArray()
            };
            string path = ResolveProjectPath(projectRoot, StatePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(saved, true));
        }

        private static void GenerateFontAssets(Manifest manifest, string projectRoot, ImportReport report)
        {
            foreach (ImportItem item in Expand(manifest).Where(item => item.kind == "font"))
            {
                string importedPath = ProjectRelativePath(projectRoot, ResolveDestination(projectRoot, item));
                Font font = AssetDatabase.LoadAssetAtPath<Font>(importedPath);
                if (font == null)
                {
                    Fail(report, item.dest, "Imported font could not be loaded: " + importedPath);
                    continue;
                }

                string assetPath = string.IsNullOrWhiteSpace(item.generatedAssetPath)
                    ? Path.ChangeExtension(importedPath, ".asset").Replace('\\', '/')
                    : item.generatedAssetPath.Replace('\\', '/');
                TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
                if (existing != null && !report.ImportedPaths.Contains(Path.GetFullPath(importedPath)))
                    continue;
                if (existing != null)
                    AssetDatabase.DeleteAsset(assetPath);
                TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(font, 56, 4, GlyphRenderMode.RASTER_HINTED, 512, 512);
                if (fontAsset == null)
                {
                    Fail(report, item.dest, "TextMesh Pro could not create the LHAN font asset.");
                    continue;
                }
                fontAsset.name = "LHAN_Pixel SDF";
                AssetDatabase.CreateAsset(fontAsset, assetPath);
                if (fontAsset.material != null) AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                if (fontAsset.atlasTexture != null)
                {
                    fontAsset.atlasTexture.filterMode = FilterMode.Point;
                    AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
                }
                EditorUtility.SetDirty(fontAsset);
                AssetDatabase.SaveAssets();
            }
        }

        private static void CreateSpriteAliases(Manifest manifest, string projectRoot, ImportReport report)
        {
            foreach (ImportItem item in Expand(manifest))
            {
                SpriteSlice[] slices = GetSpriteSlices(item);
                string[] aliases = (item.aliases ?? Array.Empty<string>())
                    .Concat(slices.Select(slice => slice.name))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (aliases.Length == 0)
                    continue;

                string texturePath = ProjectRelativePath(projectRoot, ResolveDestination(projectRoot, item));
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
                foreach (string alias in aliases)
                {
                    string sourceName = string.IsNullOrWhiteSpace(item.sourceSpriteName) ? alias : item.sourceSpriteName;
                    Sprite source = assets.OfType<Sprite>().FirstOrDefault(sprite => sprite.name == sourceName);
                    if (source == null)
                    {
                        Fail(report, item.dest, "Sliced sprite was not produced by the texture importer: " + alias);
                        continue;
                    }

                    string aliasPath = "Assets/LHAN/Imported/Resources/LHAN/Sprites/" + alias + ".asset";
                    if (AssetDatabase.LoadAssetAtPath<Sprite>(aliasPath) != null &&
                        !report.ImportedPaths.Contains(Path.GetFullPath(texturePath)))
                        continue;
                    if (AssetDatabase.LoadAssetAtPath<Sprite>(aliasPath) != null)
                        AssetDatabase.DeleteAsset(aliasPath);
                    EnsureAssetFolder(Path.GetDirectoryName(aliasPath).Replace('\\', '/'));
                    Sprite copy = UnityEngine.Object.Instantiate(source);
                    copy.name = alias;
                    AssetDatabase.CreateAsset(copy, aliasPath);
                }
            }
        }

        private static void EnsureAssetFolder(string folder)
        {
            string[] parts = folder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static string ProjectRelativePath(string projectRoot, string absolutePath)
        {
            return absolutePath.Substring(Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar).Length + 1)
                .Replace('\\', '/');
        }

        private static void Fail(ImportReport report, string path, string message)
        {
            report.Failed++;
            string error = (string.IsNullOrEmpty(path) ? string.Empty : path + ": ") + message;
            report.Errors.Add(error);
            Debug.LogError("[LHAN] " + error);
        }

        private sealed class ImportReport
        {
            public int Imported;
            public int Skipped;
            public int Failed;
            public readonly List<string> Errors = new List<string>();
            public readonly HashSet<string> ImportedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
