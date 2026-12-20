using System;
using System.IO;
using FG.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FG.Data.Tests
{
    public class CharacterPackLoaderTests
    {
        private string _temporaryPack;

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(_temporaryPack) && Directory.Exists(_temporaryPack))
                Directory.Delete(_temporaryPack, true);
            _temporaryPack = null;
        }

        [Test]
        public void BuiltInTrainingPackLoadsThroughCommunityLoader()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Characters", "training");
            PackScanResult result = CharacterPackLoader.LoadDirectory(path);

            Assert.AreEqual(0, result.Diagnostics.Count);
            Assert.AreEqual(1, result.Packs.Count);
            CharacterDefinition character = result.Packs[0];
            Assert.AreEqual("training", character.Id);
            Assert.AreEqual(8, character.MoveCount);
            Assert.AreEqual(8, character.SlotCount);
            Assert.AreEqual(1, character.HurtboxCount);
            Assert.IsTrue(character.TryGetMoveForSlot("5L", out MoveDefinition jab));
            Assert.AreEqual(5, jab.Startup);
            Assert.AreEqual(14, jab.TotalFrames);
        }

        [Test]
        public void M5ComboAndReversalFieldsCompileFromBuiltInPack()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Characters", "training");
            PackScanResult result = CharacterPackLoader.LoadDirectory(path);

            Assert.AreEqual(0, result.Diagnostics.Count);
            CharacterDefinition character = result.Packs[0];
            Assert.AreEqual(4, character.ComboRules.JuggleBudget);
            Assert.AreEqual(200, character.ComboRules.GetDamageScalePermille(9, 1000));
            Assert.AreEqual(3, character.ComboRules.WakeupThrowInvulnerabilityTicks);
            Assert.AreEqual(1, character.ComboRules.MaxOtgHitsPerCombo);
            Assert.IsTrue(character.TryGetMoveForSlot("5H", out MoveDefinition launcher));
            Assert.AreEqual(KnockdownType.Soft, launcher.Knockdown);
            Assert.IsTrue(launcher.HasLaunch);
            Assert.IsTrue(character.TryGetMoveForSlot("j.M", out MoveDefinition airFollowup));
            Assert.AreEqual(1, airFollowup.JuggleCost);
            Assert.IsTrue(character.TryGetMoveForSlot("623H", out MoveDefinition reversal));
            Assert.IsTrue(reversal.IsReversal);
        }

        [Test]
        public void InvalidM5DamageScalingIsRejectedWithPackDiagnostic()
        {
            CopyBuiltInPack();
            string path = Path.Combine(_temporaryPack, "character.json");
            string json = File.ReadAllText(path)
                .Replace("[1000, 1000, 900, 800, 700, 600, 500, 400, 300, 200]",
                    "[900, 1000, 900, 800, 700, 600, 500, 400, 300, 200]");
            File.WriteAllText(path, json);

            PackScanResult result = CharacterPackLoader.LoadDirectory(_temporaryPack);

            Assert.AreEqual(0, result.Packs.Count);
            Assert.AreEqual(1, result.Diagnostics.Count);
            StringAssert.Contains("must begin at 1000", result.Diagnostics[0].Message);
        }

        [Test]
        public void M4MoveBindingsAndCombatWindowsCompileIntoDefinitions()
        {
            CopyBuiltInPack();
            string path = Path.Combine(_temporaryPack, "moves", "5L.json");
            string json = File.ReadAllText(path)
                .Replace("\"slot\": \"5L\",",
                    "\"slot\": \"5L\",\n  \"type\": \"Projectile\",\n  \"input\": {\"buttons\":[\"Heavy\"],\"motion\":\"QuarterCircleForward\",\"motionWindowTicks\":18,\"buttonLeniencyTicks\":2,\"priority\":5},\n  \"throwTechWindowTicks\": 7,")
                .Replace("\"hitboxes\": [",
                    "\"cancels\": [{\"frameStart\":5,\"frameEnd\":8,\"on\":[\"hit\",\"block\"],\"targetSlots\":[\"5M\"]}],\n  \"invulnerability\": [{\"frameStart\":1,\"frameEnd\":2,\"mask\":[\"Full\"]}],\n  \"projectile\": {\"spawnFrame\":5,\"spawnXRaw\":100,\"spawnYRaw\":650,\"speedRaw\":200,\"lifetimeTicks\":30},\n  \"hitboxes\": [");
            File.WriteAllText(path, json);

            PackScanResult result = CharacterPackLoader.LoadDirectory(_temporaryPack);

            Assert.AreEqual(0, result.Diagnostics.Count);
            Assert.IsTrue(result.Packs[0].TryGetMoveForSlot("5L", out MoveDefinition compiled));
            Assert.AreEqual(MoveType.Projectile, compiled.Type);
            Assert.AreEqual(MotionCommand.QuarterCircleForward, compiled.Input.Motion);
            Assert.AreEqual(InputButtons.Heavy, compiled.Input.Buttons);
            Assert.AreEqual(7, compiled.ThrowTechWindowTicks);
            Assert.AreEqual(1, compiled.CancelRuleCount);
            Assert.AreEqual(1, compiled.InvulnerabilityWindowCount);
            Assert.IsTrue(compiled.HasProjectile);
        }

        [Test]
        public void ProjectileMoveWithoutProjectileSettingsIsRejected()
        {
            CopyBuiltInPack();
            string path = Path.Combine(_temporaryPack, "moves", "5L.json");
            string json = File.ReadAllText(path).Replace("\"slot\": \"5L\",",
                "\"slot\": \"5L\",\n  \"type\": \"Projectile\",");
            File.WriteAllText(path, json);

            PackScanResult result = CharacterPackLoader.LoadDirectory(_temporaryPack);

            Assert.AreEqual(0, result.Packs.Count);
            Assert.AreEqual(1, result.Diagnostics.Count);
            StringAssert.Contains("Projectile moves must provide", result.Diagnostics[0].Message);
        }

        [Test]
        public void UnknownPropertiesAreRejectedAsPackDiagnostics()
        {
            CopyBuiltInPack();
            string manifest = Path.Combine(_temporaryPack, "pack.json");
            string json = File.ReadAllText(manifest);
            json = json.Replace("\"formatVersion\": 1", "\"formatVersion\": 1, \"unexpected\": true");
            File.WriteAllText(manifest, json);

            PackScanResult result = CharacterPackLoader.LoadDirectory(_temporaryPack);

            Assert.AreEqual(0, result.Packs.Count);
            Assert.AreEqual(1, result.Diagnostics.Count);
            StringAssert.Contains("unexpected", result.Diagnostics[0].Message);
        }

        [Test]
        public void FloatingPointPackValuesAreRejected()
        {
            CopyBuiltInPack();
            string character = Path.Combine(_temporaryPack, "character.json");
            string json = File.ReadAllText(character);
            json = json.Replace("\"maxHealth\": 1000", "\"maxHealth\": 1000.5");
            File.WriteAllText(character, json);

            PackScanResult result = CharacterPackLoader.LoadDirectory(_temporaryPack);

            Assert.AreEqual(0, result.Packs.Count);
            Assert.AreEqual(1, result.Diagnostics.Count);
            StringAssert.Contains("JSON integers", result.Diagnostics[0].Message);
        }

        [Test]
        public void UnsupportedFormatVersionIsRejectedWithoutThrowing()
        {
            CopyBuiltInPack();
            string manifest = Path.Combine(_temporaryPack, "pack.json");
            string json = File.ReadAllText(manifest);
            json = json.Replace("\"formatVersion\": 1", "\"formatVersion\": 2");
            File.WriteAllText(manifest, json);

            PackScanResult result = CharacterPackLoader.LoadDirectory(_temporaryPack);

            Assert.AreEqual(0, result.Packs.Count);
            Assert.AreEqual(1, result.Diagnostics.Count);
            StringAssert.Contains("Unsupported formatVersion", result.Diagnostics[0].Message);
        }

        [Test]
        public void ExecutableContentIsRejectedFromMediaFolders()
        {
            CopyBuiltInPack();
            string sprites = Path.Combine(_temporaryPack, "sprites");
            Directory.CreateDirectory(sprites);
            File.WriteAllText(Path.Combine(sprites, "payload.dll"), "not a supported asset");

            PackScanResult result = CharacterPackLoader.LoadDirectory(_temporaryPack);

            Assert.AreEqual(0, result.Packs.Count);
            Assert.AreEqual(1, result.Diagnostics.Count);
            StringAssert.Contains("Unsupported media file", result.Diagnostics[0].Message);
        }

        private void CopyBuiltInPack()
        {
            _temporaryPack = Path.Combine(Path.GetTempPath(), "FG-Pack-Test-" + Guid.NewGuid().ToString("N"));
            string source = Path.Combine(Application.streamingAssetsPath, "Characters", "training");
            Directory.CreateDirectory(Path.Combine(_temporaryPack, "moves"));
            File.Copy(Path.Combine(source, "pack.json"), Path.Combine(_temporaryPack, "pack.json"));
            File.Copy(Path.Combine(source, "character.json"), Path.Combine(_temporaryPack, "character.json"));
            string[] moves = Directory.GetFiles(Path.Combine(source, "moves"), "*.json");
            for (int i = 0; i < moves.Length; i++)
                File.Copy(moves[i], Path.Combine(_temporaryPack, "moves", Path.GetFileName(moves[i])));
        }
    }
}
