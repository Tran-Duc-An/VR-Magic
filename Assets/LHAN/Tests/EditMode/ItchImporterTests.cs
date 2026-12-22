using System;
using System.IO;
using LHAN.EditorTools;
using NUnit.Framework;
using UnityEditor;

namespace LHAN.Tests
{
    public sealed class ItchImporterTests
    {
        private const string FixtureRoot = "Assets/LHAN/Tests/EditMode/_ImporterFixtures";

        [Test]
        public void ManifestContainsImportGroupsAndSpriteMetadata()
        {
            ItchImporter.Manifest manifest = ItchImporter.LoadManifest();
            Assert.That(manifest.groups.Length, Is.GreaterThan(0));
            Assert.That(manifest.items.Length, Is.GreaterThan(0));

            ItchImporter.ImportItem panel = ItchImporter.FindManifestItem(
                "Assets/LHAN/Imported/Resources/LHAN/Sprout/dialog box.png");
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.slices, Has.Length.EqualTo(1));
            Assert.That(panel.slices[0].name, Is.EqualTo("panel_square"));

            ItchImporter.ImportItem buttons = ItchImporter.FindManifestItem(
                "Assets/LHAN/Imported/Resources/LHAN/Sprout/Square Buttons 26x26.png");
            ItchImporter.SpriteSlice[] slices = ItchImporter.GetSpriteSlices(buttons);
            Assert.That(slices, Has.Length.EqualTo(8));
            Assert.That(slices[7].name, Is.EqualTo("btn_sq_down_3"));
            Assert.That(slices[7].y, Is.EqualTo(155));
        }

        [Test]
        public void LooseFileCopyIsIdempotentAndReplacesChangedSources()
        {
            string source = FixtureRoot + "/source.bin";
            string destination = FixtureRoot + "/output.bin";
            string sourcePath = Path.GetFullPath(source);
            string destinationPath = Path.GetFullPath(destination);
            Directory.CreateDirectory(Path.GetDirectoryName(sourcePath));

            try
            {
                File.WriteAllText(sourcePath, "first");
                File.SetLastWriteTimeUtc(sourcePath, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                Assert.That(ItchImporter.CopyFileIfChanged(sourcePath, destinationPath), Is.True);
                Assert.That(File.ReadAllText(destinationPath), Is.EqualTo("first"));
                Assert.That(ItchImporter.CopyFileIfChanged(sourcePath, destinationPath), Is.False);

                File.WriteAllText(sourcePath, "second version");
                File.SetLastWriteTimeUtc(sourcePath, new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc));
                Assert.That(ItchImporter.CopyFileIfChanged(sourcePath, destinationPath), Is.True);
                Assert.That(File.ReadAllText(destinationPath), Is.EqualTo("second version"));
            }
            finally
            {
                AssetDatabase.DeleteAsset(FixtureRoot);
                if (Directory.Exists(FixtureRoot))
                    Directory.Delete(FixtureRoot, true);
                string metaPath = FixtureRoot + ".meta";
                if (File.Exists(metaPath))
                    File.Delete(metaPath);
                AssetDatabase.Refresh();
            }
        }
    }
}
