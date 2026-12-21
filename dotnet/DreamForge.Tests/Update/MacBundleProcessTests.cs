// SPDX-License-Identifier: GPL-3.0-only
// macOS: Velopack's own locator finds the installed app through MacBundleProcess (Runtime/Update/MacBundleProcess.cs).
using System;
using System.IO;
using DreamForge.Update;
using NUnit.Framework;
using Velopack.Locators;

namespace DreamForge.Tests.Update
{
    public class MacBundleProcessTests
    {
        /// <summary>
        /// In an app laid out as the macOS installer leaves it (Contents/MacOS/UpdateMac, sq.version), Velopack's locator,
        /// given the player's Contents folder, finds the bundle, the package's id and version and its updater. Without that
        /// the player counts as not installed and never looks for an update, and nothing on the screen says so.
        /// </summary>
        [Test]
        public void VelopacksLocatorFindsTheInstalledBundle()
        {
            if (!OperatingSystem.IsMacOS())
            {
                Assert.Ignore("Velopack's macOS locator only runs on macOS");
                return;
            }
            string root = Path.Combine(Path.GetTempPath(), "dreamforge-bundle-" + Guid.NewGuid().ToString("N"));
            string home = Environment.GetEnvironmentVariable("HOME");
            try
            {
                // The locator writes its log to ~/Library/Logs: a home of the test's own keeps it out of the user's.
                Directory.CreateDirectory(Path.Combine(root, "home", "Library", "Logs"));
                Environment.SetEnvironmentVariable("HOME", Path.Combine(root, "home"));

                string app = Path.Combine(root, "Applications", "DreamForge.app");
                string macos = Path.Combine(app, "Contents", "MacOS");
                Directory.CreateDirectory(macos);
                Directory.CreateDirectory(Path.Combine(app, "Contents", "Resources"));
                File.WriteAllText(Path.Combine(macos, "DreamForge"), "player");
                File.WriteAllText(Path.Combine(macos, "UpdateMac"), "updater");
                // As vpk 1.2.161 writes it (tools/velopack/pack.sh osx).
                File.WriteAllText(Path.Combine(app, "Contents", "Resources", "sq.version"),
                    "<?xml version=\"1.0\" encoding=\"utf-8\"?><package xmlns=\"http://schemas.microsoft.com/packaging/2010/07/nuspec.xsd\"><metadata>" +
                    "<id>DreamForge</id><title>DreamForge</title><description>DreamForge</description><authors>wittchen</authors>" +
                    "<version>0.1.0</version><channel>osx</channel><mainExe>Contents/MacOS/DreamForge</mainExe><os>osx</os><rid>osx</rid>" +
                    "</metadata></package>");

                // The locator keeps its log file open in the test's home; deleting the folder at the end is harmless on macOS.
                var locator = new OsxVelopackLocator(new MacBundleProcess(Path.Combine(app, "Contents"), "DreamForge", null), null);

                Assert.That(locator.AppId, Is.EqualTo("DreamForge"), "the package's id from sq.version");
                Assert.That(locator.RootAppDir, Is.EqualTo(app), "the bundle Velopack's updater replaces");
                Assert.That(locator.CurrentlyInstalledVersion?.ToString(), Is.EqualTo("0.1.0"));
                Assert.That(locator.UpdateExePath, Is.EqualTo(Path.Combine(macos, "UpdateMac")));
                Assert.That(locator.Channel, Is.EqualTo("osx"), "the releases file it reads: releases.osx.json");

                // The path decides: the same layout outside an app bundle is no installed copy.
                string loose = Path.Combine(root, "loose", "Contents");
                Directory.CreateDirectory(Path.Combine(loose, "MacOS"));
                File.Copy(Path.Combine(macos, "UpdateMac"), Path.Combine(loose, "MacOS", "UpdateMac"));
                File.Copy(Path.Combine(app, "Contents", "Resources", "sq.version"), Path.Combine(loose, "MacOS", "sq.version"));
                Assert.That(new OsxVelopackLocator(new MacBundleProcess(loose, "DreamForge", null), null).AppId, Is.Null, "not in a .app");
            }
            finally
            {
                Environment.SetEnvironmentVariable("HOME", home);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
