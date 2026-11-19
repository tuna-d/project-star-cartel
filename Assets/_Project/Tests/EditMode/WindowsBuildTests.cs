using System;
using System.IO;
using NUnit.Framework;
using StarCartel.EditorTools;
using UnityEditor;
using UnityEngine.Rendering;

namespace StarCartel.Tests
{
    public sealed class WindowsBuildTests
    {
        [Test]
        public void ProjectSetupAppliesExplicitWindowsGraphicsApisInFallbackOrder()
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            var previousAutomatic = PlayerSettings.GetUseDefaultGraphicsAPIs(target);
            var previousApis = PlayerSettings.GetGraphicsAPIs(target);
            try
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, true);
                ProjectSetup.ApplyWindowsGraphicsApis();

                Assert.That(PlayerSettings.GetUseDefaultGraphicsAPIs(target), Is.False);
                Assert.That(PlayerSettings.GetGraphicsAPIs(target),
                    Is.EqualTo(new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 }));
            }
            finally
            {
                PlayerSettings.SetGraphicsAPIs(target, previousApis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, previousAutomatic);
            }
        }

        [Test]
        public void CleanupRemovesBurstDebugFoldersAndKeepsPlayerData()
        {
            var output = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                var debugFolder = Directory.CreateDirectory(Path.Combine(output, "StarCartel_BurstDebugInformation_DoNotShip"));
                File.WriteAllText(Path.Combine(debugFolder.FullName, "burst.pdb"), "debug information");
                var previousBuildDebugFolder = Directory.CreateDirectory(Path.Combine(output, "Previous_BurstDebugInformation_DoNotShip"));
                var dataFolder = Directory.CreateDirectory(Path.Combine(output, "StarCartel_Data"));

                WindowsBuild.RemoveBurstDebugInformation(output);
                WindowsBuild.RemoveBurstDebugInformation(output);

                Assert.That(Directory.Exists(debugFolder.FullName), Is.False);
                Assert.That(Directory.Exists(previousBuildDebugFolder.FullName), Is.False);
                Assert.That(Directory.Exists(dataFolder.FullName), Is.True);
            }
            finally
            {
                Directory.Delete(output, recursive: true);
            }
        }
    }
}
