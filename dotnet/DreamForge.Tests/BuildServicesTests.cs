// SPDX-License-Identifier: GPL-3.0-only
// Unity's online services and engine diagnostics off in a player build (Editor/BuildServices.cs, called by PlayerBuild):
// the versioned settings have every switch off and no Unity Cloud binding, and the check finds a switch that is on or
// missing, nested ones included, and a binding field that is set or missing.
using System.IO;
using DreamForge.Build;
using DreamForge.Tests.Architecture;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class BuildServicesTests
    {
        static string SettingsFolder() => Path.Combine(RepoRoot.Find(), "Unity_DF_Alternative", "ProjectSettings");

        /// <summary>The committed ProjectSettings turn none of Unity's services on: a build starts from them.</summary>
        [Test]
        public void TheVersionedSettingsHaveEveryServiceOff()
        {
            Assert.That(BuildServices.OnInFolder(SettingsFolder()), Is.Empty);
        }

        /// <summary>The committed ProjectSettings bind the project to no Unity Cloud project or organization.</summary>
        [Test]
        public void TheVersionedSettingsBindNoUnityCloudProject()
        {
            Assert.That(BuildServices.BoundInFolder(SettingsFolder()), Is.Empty);
        }

        /// <summary>
        /// An organization set is found without its value in the line, and a missing project name counts as set; the empty
        /// project id stays unbound.
        /// </summary>
        [Test]
        public void ABindingFieldSetOrMissingIsFound()
        {
            string player = File.ReadAllText(Path.Combine(SettingsFolder(), BuildServices.PlayerFile));
            string bound = player.Replace("  organizationId: \n", "  organizationId: someorg\n").Replace("  projectName: \n", "");
            Assert.That(bound.Length, Is.EqualTo(player.Length + "someorg".Length - "  projectName: \n".Length));
            var found = BuildServices.Bound(s => BuildServices.TextFromYaml(bound, s.Path));
            Assert.That(found, Is.EquivalentTo(new[]
            {
                "ProjectSettings.asset organizationId (Unity Cloud organization): set (7 characters)",
                "ProjectSettings.asset projectName (Unity Cloud project name): field not found",
            }));
        }

        /// <summary>
        /// A nested switch turned on is found by its own path (the top-level m_Enabled of the same file, same name, stays off), and a
        /// missing field counts as not off.
        /// </summary>
        [Test]
        public void ASwitchOnOrMissingIsFoundByItsPath()
        {
            string folder = SettingsFolder();
            string connect = File.ReadAllText(Path.Combine(folder, BuildServices.ConnectFile));
            string player = File.ReadAllText(Path.Combine(folder, BuildServices.PlayerFile));
            string insightsOn = connect.Replace("    m_EngineDiagnosticsEnabled: 0\n    m_Enabled: 0", "    m_EngineDiagnosticsEnabled: 0\n    m_Enabled: 1");
            Assert.That(insightsOn, Is.Not.EqualTo(connect));
            Assert.That(BuildServices.FromYaml(insightsOn, "InsightsSettings.m_Enabled"), Is.EqualTo(1));
            Assert.That(BuildServices.FromYaml(insightsOn, "m_Enabled"), Is.EqualTo(0));
            Assert.That(BuildServices.FromYaml(insightsOn, "UnityAnalyticsSettings.m_Enabled"), Is.EqualTo(0));

            string noSubmit = player.Replace("  submitAnalytics: 0\n", "");
            Assert.That(noSubmit, Is.Not.EqualTo(player));
            var on = BuildServices.On(s => BuildServices.FromYaml(s.File == BuildServices.ConnectFile ? insightsOn : noSubmit, s.Path));
            Assert.That(on, Is.EquivalentTo(new[]
            {
                "UnityConnectSettings.asset InsightsSettings.m_Enabled (Insights): 1",
                "ProjectSettings.asset submitAnalytics (hardware statistics): field not found",
            }));
        }
    }
}
