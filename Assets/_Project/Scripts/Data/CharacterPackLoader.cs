using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using System.Collections.ObjectModel;
using FG.Sim;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FG.Data
{
    public sealed class PackDiagnostic
    {
        public string Path { get; }
        public string Message { get; }

        internal PackDiagnostic(string path, string message)
        {
            Path = path;
            Message = message;
        }

        public override string ToString() => $"{Path}: {Message}";
    }

    public sealed class PackScanResult
    {
        private readonly ReadOnlyCollection<CharacterDefinition> _packs;
        private readonly ReadOnlyCollection<PackDiagnostic> _diagnostics;

        public IReadOnlyList<CharacterDefinition> Packs => _packs;
        public IReadOnlyList<PackDiagnostic> Diagnostics => _diagnostics;

        internal PackScanResult(List<CharacterDefinition> packs, List<PackDiagnostic> diagnostics)
        {
            _packs = Array.AsReadOnly(packs.ToArray());
            _diagnostics = Array.AsReadOnly(diagnostics.ToArray());
        }
    }

    public static class CharacterPackLoader
    {
        public const int MaxMoves = 64;
        public const int MaxPacksPerRoot = 128;
        public const int MaxFileBytes = 131072;
        public const int MaxPackBytes = 2097152;
        public const int MaxMediaFiles = 128;
        public const int MaxMediaFileBytes = 8388608;
        public const long MaxMediaBytes = 16777216;
        private const int SupportedFormatVersion = 1;

        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            TypeNameHandling = TypeNameHandling.None,
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Decimal,
            MaxDepth = 16,
            MetadataPropertyHandling = MetadataPropertyHandling.Ignore
        };

        public static PackScanResult Scan(params string[] roots)
        {
            if (roots == null)
                throw new ArgumentNullException(nameof(roots));
            if (roots.Length > 8)
                throw new ArgumentOutOfRangeException(nameof(roots), "At most eight pack roots can be scanned.");

            var packs = new List<CharacterDefinition>();
            var diagnostics = new List<PackDiagnostic>();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);

            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                string root = roots[rootIndex];
                if (string.IsNullOrWhiteSpace(root))
                {
                    diagnostics.Add(new PackDiagnostic(string.Empty, "Pack root path is empty."));
                    continue;
                }

                try
                {
                    if (!Directory.Exists(root))
                    {
                        diagnostics.Add(new PackDiagnostic(root, "Pack root directory does not exist."));
                        continue;
                    }
                    RejectReparsePoint(root);
                    string[] directories = Directory.GetDirectories(root);
                    Array.Sort(directories, StringComparer.Ordinal);
                    if (directories.Length > MaxPacksPerRoot)
                        diagnostics.Add(new PackDiagnostic(root, $"Only the first {MaxPacksPerRoot} sorted pack folders are scanned."));
                    for (int i = 0; i < Math.Min(directories.Length, MaxPacksPerRoot); i++)
                    {
                        try
                        {
                            CharacterDefinition pack = LoadOne(directories[i]);
                            if (!seenIds.Add(pack.Id))
                            {
                                diagnostics.Add(new PackDiagnostic(directories[i],
                                    $"Duplicate pack ID '{pack.Id}' was rejected; the first valid pack is retained."));
                                continue;
                            }
                            packs.Add(pack);
                        }
                        catch (Exception exception) when (IsPackError(exception))
                        {
                            diagnostics.Add(new PackDiagnostic(directories[i], exception.Message));
                        }
                    }
                }
                catch (Exception exception) when (IsPackError(exception))
                {
                    diagnostics.Add(new PackDiagnostic(root, exception.Message));
                }
            }

            packs.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            return new PackScanResult(packs, diagnostics);
        }

        public static PackScanResult LoadDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("Pack directory is required.", nameof(directory));

            var packs = new List<CharacterDefinition>();
            var diagnostics = new List<PackDiagnostic>();
            try
            {
                packs.Add(LoadOne(directory));
            }
            catch (Exception exception) when (IsPackError(exception))
            {
                diagnostics.Add(new PackDiagnostic(directory, exception.Message));
            }
            return new PackScanResult(packs, diagnostics);
        }

        private static CharacterDefinition LoadOne(string directory)
        {
            string root = Path.GetFullPath(directory);
            if (!Directory.Exists(root))
                throw new DirectoryNotFoundException("Pack directory does not exist.");
            RejectReparsePoint(root);

            string manifestPath = ResolveFile(root, "pack.json");
            string characterPath = ResolveFile(root, "character.json");
            string movesPath = ResolveDirectory(root, "moves");
            var byteBudget = new ByteBudget();
            PackManifest manifest = ReadJson<PackManifest>(root, manifestPath, byteBudget);
            CharacterFile character = ReadJson<CharacterFile>(root, characterPath, byteBudget);
            if (manifest == null || character == null)
                throw new InvalidDataException("Pack manifest and character definition must be JSON objects.");

            if (manifest.FormatVersion != SupportedFormatVersion)
                throw new InvalidDataException($"Unsupported formatVersion {manifest.FormatVersion}; supported version is {SupportedFormatVersion}.");
            ValidateIdentifier(manifest.Id, "pack id");
            ValidateText(manifest.Name, "pack name", 96);
            ValidateText(manifest.Author, "pack author", 96);
            if (character.MaxHealth < 1 || character.MaxHealth > 100000)
                throw new InvalidDataException("maxHealth must be between 1 and 100000.");

            ValidateDirectoryEntries(root, movesPath);
            string[] moveFiles = Directory.GetFiles(movesPath, "*.json", SearchOption.TopDirectoryOnly);
            Array.Sort(moveFiles, StringComparer.Ordinal);
            if (moveFiles.Length < 1 || moveFiles.Length > MaxMoves)
                throw new InvalidDataException($"A pack must contain between 1 and {MaxMoves} move files.");

            var moveDtos = new List<MoveFile>(moveFiles.Length);
            for (int i = 0; i < moveFiles.Length; i++)
                moveDtos.Add(ReadJson<MoveFile>(root, moveFiles[i], byteBudget));
            moveDtos.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));

            var moves = new MoveDefinition[moveDtos.Count];
            var moveIds = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < moveDtos.Count; i++)
            {
                MoveFile dto = moveDtos[i];
                if (dto == null)
                    throw new InvalidDataException("Move files must contain JSON objects, not null.");
                ValidateIdentifier(dto.Id, "move id");
                if (moveIds.ContainsKey(dto.Id))
                    throw new InvalidDataException($"Duplicate move id '{dto.Id}'.");
                moveIds.Add(dto.Id, i);
                moves[i] = CompileMove(dto, i);
            }

            if (character.Slots == null || character.Slots.Length > MaxMoves)
                throw new InvalidDataException($"slots must contain between 1 and {MaxMoves} entries.");
            var slots = new MoveSlot[character.Slots.Length];
            for (int i = 0; i < character.Slots.Length; i++)
            {
                SlotFile slot = character.Slots[i];
                if (slot == null)
                    throw new InvalidDataException("Slot entries cannot be null.");
                ValidateSlot(slot.Slot);
                if (slot.MoveId == null || !moveIds.TryGetValue(slot.MoveId, out int moveId))
                    throw new InvalidDataException($"Slot '{slot.Slot}' refers to unknown move ID '{slot.MoveId}'.");
                slots[i] = new MoveSlot(slot.Slot, moveId);
                if (!string.Equals(moveDtos[moveId].Slot, slot.Slot, StringComparison.Ordinal))
                    throw new InvalidDataException($"Move '{slot.MoveId}' slot metadata does not match character slot '{slot.Slot}'.");
            }

            if (slots.Length != moves.Length)
                throw new InvalidDataException("Every move must be referenced by exactly one character slot.");

            FighterMovementSettings movement = CompileMovement(character.Movement);
            MobilitySettings mobility = CompileMobility(character.Mobility);
            CombatBox pushbox = CompileBox(character.Boxes?.Push, "push");
            CombatBox[] hurtboxes = CompileBoxes(character.Boxes?.Hurt, "hurt", 1, 8);
            CombatBox[] throwboxes = CompileBoxes(character.Boxes?.Throw, "throw", 0, 8);
            CombatBox proximity = CompileBox(character.Boxes?.Proximity, "proximity");
            ComboRules comboRules = CompileComboRules(character.Combo);

            return new CharacterDefinition(manifest.Id, manifest.Name, manifest.Author, manifest.FormatVersion,
                character.MaxHealth, movement, mobility, pushbox, hurtboxes, throwboxes, proximity,
                moves, slots, comboRules);
        }

        private static MoveDefinition CompileMove(MoveFile dto, int id)
        {
            ValidateText(dto.Name, "move name", 96);
            ValidateSlot(dto.Slot);
            if (dto.Frames == null || dto.Properties == null || dto.Hitboxes == null ||
                dto.Hitboxes.Length < 1 || dto.Hitboxes.Length > 16)
                throw new InvalidDataException($"Move '{dto.Id}' needs frames, properties, and 1-16 hitboxes.");
            if (!Enum.TryParse(dto.Type, true, out MoveType type) || !Enum.IsDefined(typeof(MoveType), type))
                throw new InvalidDataException($"Move '{dto.Id}' has unsupported type '{dto.Type}'.");

            var hitboxes = new MoveHitbox[dto.Hitboxes.Length];
            for (int i = 0; i < hitboxes.Length; i++)
            {
                HitboxFile source = dto.Hitboxes[i];
                if (!Enum.TryParse(source.Guard, false, out GuardType guard) ||
                    !Enum.IsDefined(typeof(GuardType), guard))
                    throw new InvalidDataException($"Move '{dto.Id}' has unsupported guard type '{source.Guard}'.");
                hitboxes[i] = new MoveHitbox(source.FrameStart, source.FrameEnd,
                    CompileBox(source.Rect, $"move '{dto.Id}' hitbox"), source.Priority, guard, source.HitIndex);
            }

            MoveInputBinding input = CompileInput(dto.Input, dto.Slot, type);
            CancelRule[] cancelRules = CompileCancelRules(dto.Cancels, dto.Id);
            InvulnerabilityWindow[] invulnerability = CompileInvulnerability(dto.Invulnerability, dto.Id);
            ProjectileDefinition? projectile = dto.Projectile == null
                ? (ProjectileDefinition?)null
                : new ProjectileDefinition(dto.Projectile.SpawnFrame, dto.Projectile.SpawnXRaw,
                    dto.Projectile.SpawnYRaw, dto.Projectile.SpeedRaw, dto.Projectile.LifetimeTicks);
            MoveProperties properties = dto.Properties;
            if (!Enum.TryParse(properties.Knockdown, true, out KnockdownType knockdown) ||
                !Enum.IsDefined(typeof(KnockdownType), knockdown))
                throw new InvalidDataException($"Move '{dto.Id}' has unsupported knockdown type '{properties.Knockdown}'.");
            LaunchFile launch = properties.Launch;
            return new MoveDefinition(id, dto.Id, dto.Name, dto.Slot,
                dto.Frames.Startup, dto.Frames.Active, dto.Frames.Recovery,
                properties.Damage, properties.Hitstun, properties.Blockstun,
                properties.Hitstop, properties.Blockstop, properties.PushbackHit,
                properties.PushbackBlock, hitboxes, type, input, dto.ThrowTechWindowTicks,
                cancelRules, invulnerability, projectile,
                properties.ComboScalingPermille, properties.JuggleCost, knockdown,
                launch?.VelocityXRaw ?? 0, launch?.VelocityYRaw ?? 0,
                properties.CanHitKnockdown, dto.Reversal);
        }

        private static ComboRules CompileComboRules(ComboRulesFile source)
        {
            if (source == null)
                return ComboRules.Default;
            return new ComboRules(source.DamageScalingPermille, source.DamageFloorPermille,
                source.HitstunDecayStepPermille, source.MinimumHitstunPermille,
                source.JuggleBudget, source.JuggleGravityStepPermille,
                source.MaximumJuggleGravityPermille, source.SoftKnockdownTicks,
                source.HardKnockdownTicks, source.QuickRiseTicks, source.WakeupTicks,
                source.ReversalBufferTicks, source.WakeupThrowInvulnerabilityTicks,
                source.MaxOtgHitsPerCombo);
        }

        private static MoveInputBinding CompileInput(InputFile source, string slot, MoveType type)
        {
            if (source == null)
            {
                if (type == MoveType.Throw)
                    return new MoveInputBinding(InputButtons.Light | InputButtons.Medium);

                if (!TryInferInput(slot, out InputButtons inferredButtons, out MotionCommand inferredMotion))
                    throw new InvalidDataException($"Move slot '{slot}' needs an explicit input binding.");
                return new MoveInputBinding(inferredButtons, inferredMotion);
            }

            if (source.Buttons == null || source.Buttons.Length < 1 || source.Buttons.Length > 3)
                throw new InvalidDataException("A move input must specify one to three attack buttons.");
            InputButtons buttons = InputButtons.None;
            for (int i = 0; i < source.Buttons.Length; i++)
            {
                if (!Enum.TryParse(source.Buttons[i], true, out InputButtons button) ||
                    (button != InputButtons.Light && button != InputButtons.Medium && button != InputButtons.Heavy))
                    throw new InvalidDataException($"Unsupported move input button '{source.Buttons[i]}'.");
                if ((buttons & button) != 0)
                    throw new InvalidDataException("Move input buttons must be unique.");
                buttons |= button;
            }

            if (!Enum.TryParse(source.Motion, true, out MotionCommand motion) ||
                !Enum.IsDefined(typeof(MotionCommand), motion))
                throw new InvalidDataException($"Unsupported motion command '{source.Motion}'.");
            return new MoveInputBinding(buttons, motion, source.MotionWindowTicks,
                source.ButtonLeniencyTicks, source.Priority);
        }

        private static bool TryInferInput(string slot, out InputButtons buttons, out MotionCommand motion)
        {
            buttons = InputButtons.None;
            motion = MotionCommand.None;
            string value = slot.StartsWith("j.", StringComparison.Ordinal) ? slot.Substring(2) : slot;
            if (value.Length < 1)
                return false;
            char suffix = value[value.Length - 1];
            switch (suffix)
            {
                case 'L': buttons = InputButtons.Light; break;
                case 'M': buttons = InputButtons.Medium; break;
                case 'H': buttons = InputButtons.Heavy; break;
                default: return false;
            }

            string prefix = value.Substring(0, value.Length - 1);
            if (prefix == "5" || prefix == "2" || prefix.Length == 0)
                return true;
            if (prefix == "236") motion = MotionCommand.QuarterCircleForward;
            else if (prefix == "214") motion = MotionCommand.QuarterCircleBack;
            else if (prefix == "623") motion = MotionCommand.DragonPunch;
            else if (prefix == "66") motion = MotionCommand.DoubleTapForward;
            else if (prefix == "44") motion = MotionCommand.DoubleTapBack;
            else return false;
            return true;
        }

        private static CancelRule[] CompileCancelRules(CancelFile[] source, string moveId)
        {
            if (source == null)
                return Array.Empty<CancelRule>();
            if (source.Length > 16)
                throw new InvalidDataException($"Move '{moveId}' exceeds the cancel rule limit.");
            var rules = new CancelRule[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                CancelFile item = source[i];
                if (item == null || item.On == null || item.TargetSlots == null)
                    throw new InvalidDataException($"Move '{moveId}' has an incomplete cancel rule.");
                CancelCondition conditions = CancelCondition.None;
                for (int conditionIndex = 0; conditionIndex < item.On.Length; conditionIndex++)
                {
                    switch (item.On[conditionIndex])
                    {
                        case "hit": conditions |= CancelCondition.Hit; break;
                        case "block": conditions |= CancelCondition.Block; break;
                        case "whiff": conditions |= CancelCondition.Whiff; break;
                        default: throw new InvalidDataException($"Move '{moveId}' has unsupported cancel condition '{item.On[conditionIndex]}'.");
                    }
                }
                rules[i] = new CancelRule(item.FrameStart, item.FrameEnd, conditions, item.TargetSlots);
            }
            return rules;
        }

        private static InvulnerabilityWindow[] CompileInvulnerability(InvulnerabilityFile[] source, string moveId)
        {
            if (source == null)
                return Array.Empty<InvulnerabilityWindow>();
            if (source.Length > 8)
                throw new InvalidDataException($"Move '{moveId}' exceeds the invulnerability window limit.");
            var windows = new InvulnerabilityWindow[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                InvulnerabilityFile item = source[i];
                if (item == null || item.Mask == null)
                    throw new InvalidDataException($"Move '{moveId}' has an incomplete invulnerability window.");
                InvulnerabilityMask mask = InvulnerabilityMask.None;
                for (int maskIndex = 0; maskIndex < item.Mask.Length; maskIndex++)
                {
                    if (!Enum.TryParse(item.Mask[maskIndex], true, out InvulnerabilityMask flag) ||
                        !Enum.IsDefined(typeof(InvulnerabilityMask), flag) || flag == InvulnerabilityMask.None)
                        throw new InvalidDataException($"Move '{moveId}' has unsupported invulnerability mask '{item.Mask[maskIndex]}'.");
                    mask |= flag;
                }
                windows[i] = new InvulnerabilityWindow(item.FrameStart, item.FrameEnd, mask);
            }
            return windows;
        }

        private static FighterMovementSettings CompileMovement(MovementFile source)
        {
            if (source == null)
                throw new InvalidDataException("character.json is missing movement settings.");
            ValidatePositiveRaw(source.ForwardWalkSpeedRaw, "forwardWalkSpeedRaw");
            ValidatePositiveRaw(source.BackwardWalkSpeedRaw, "backwardWalkSpeedRaw");
            ValidatePositiveRaw(source.GroundAccelerationRaw, "groundAccelerationRaw");
            ValidatePositiveRaw(source.GroundDecelerationRaw, "groundDecelerationRaw");
            return new FighterMovementSettings(Fix.FromRaw(source.ForwardWalkSpeedRaw),
                Fix.FromRaw(source.BackwardWalkSpeedRaw), Fix.FromRaw(source.GroundAccelerationRaw),
                Fix.FromRaw(source.GroundDecelerationRaw));
        }

        private static MobilitySettings CompileMobility(MobilityFile source)
        {
            if (source == null)
                throw new InvalidDataException("character.json is missing mobility settings.");
            return new MobilitySettings(source.PreJumpTicks, source.LandingTicks, source.TapWindow,
                source.DashTicks, source.BackDashTicks, source.AirDashTicks, source.MaxAirDashes,
                source.JumpSpeedRaw, source.AirSpeedRaw, source.GravityRaw,
                source.DashSpeedRaw, source.BackDashSpeedRaw, source.AirDashSpeedRaw);
        }

        private static CombatBox[] CompileBoxes(RectFile[] source, string name, int min, int max)
        {
            if (source == null || source.Length < min || source.Length > max)
                throw new InvalidDataException($"{name} boxes must contain {min}-{max} entries.");
            var boxes = new CombatBox[source.Length];
            for (int i = 0; i < boxes.Length; i++)
                boxes[i] = CompileBox(source[i], $"{name}[{i}]");
            return boxes;
        }

        private static CombatBox CompileBox(RectFile source, string name)
        {
            if (source == null)
                throw new InvalidDataException($"Missing {name} box.");
            return new CombatBox(source.X, source.Y, source.Width, source.Height);
        }

        private static T ReadJson<T>(string root, string path, ByteBudget budget)
        {
            EnsureContained(root, path);
            RejectReparsePoint(path);
            string text;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long length = stream.Length;
                if (length < 1 || length > MaxFileBytes)
                    throw new InvalidDataException($"'{Path.GetFileName(path)}' must be 1-{MaxFileBytes} bytes.");
                budget.Add(length);

                byte[] content = new byte[(int)length];
                int offset = 0;
                while (offset < content.Length)
                {
                    int read = stream.Read(content, offset, content.Length - offset);
                    if (read == 0)
                        throw new InvalidDataException($"'{Path.GetFileName(path)}' changed while it was being read.");
                    offset += read;
                }
                if (stream.ReadByte() != -1)
                    throw new InvalidDataException($"'{Path.GetFileName(path)}' changed while it was being read.");

                try
                {
                    using (var contentStream = new MemoryStream(content, false))
                    using (var textReader = new StreamReader(contentStream, new UTF8Encoding(false, true), true))
                        text = textReader.ReadToEnd();
                }
                catch (DecoderFallbackException exception)
                {
                    throw new InvalidDataException($"'{Path.GetFileName(path)}' is not valid UTF-8.", exception);
                }
            }

            using (var textReader = new StringReader(text))
            using (var jsonReader = new JsonTextReader(textReader)
            {
                MaxDepth = 16,
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Decimal
            })
            {
                JToken token;
                try
                {
                    token = JToken.ReadFrom(jsonReader, new JsonLoadSettings
                    {
                        DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
                        LineInfoHandling = LineInfoHandling.Load
                    });
                    if (jsonReader.Read())
                        throw new JsonReaderException("Unexpected content after the JSON document.");
                    if (token.Type != JTokenType.Object)
                        throw new InvalidDataException("Pack files must contain a JSON object at the root.");
                    RejectFloatingPointNumbers(token);
                    return token.ToObject<T>(JsonSerializer.Create(SerializerSettings));
                }
                catch (JsonException exception)
                {
                    throw new InvalidDataException($"Invalid JSON in '{Path.GetFileName(path)}': {exception.Message}", exception);
                }
            }
        }

        private static void RejectFloatingPointNumbers(JToken token)
        {
            if (token.Type == JTokenType.Float)
                throw new InvalidDataException("Pack values must be JSON integers; floating-point values are not supported.");
            if (token is JObject obj)
            {
                foreach (JProperty property in obj.Properties())
                    RejectFloatingPointNumbers(property.Value);
            }
            else if (token is JArray array)
            {
                foreach (JToken item in array)
                    RejectFloatingPointNumbers(item);
            }
        }

        private static string ResolveFile(string root, string name)
        {
            string path = Path.Combine(root, name);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Required pack file '{name}' is missing.", path);
            EnsureContained(root, path);
            return path;
        }

        private static string ResolveDirectory(string root, string name)
        {
            string path = Path.Combine(root, name);
            if (!Directory.Exists(path))
                throw new DirectoryNotFoundException($"Required pack directory '{name}' is missing.");
            EnsureContained(root, path);
            RejectReparsePoint(path);
            return path;
        }

        private static void ValidateDirectoryEntries(string root, string movesPath)
        {
            var mediaBudget = new MediaBudget();
            string[] files = Directory.GetFiles(root, "*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (name != "pack.json" && name != "character.json")
                    throw new InvalidDataException($"Unsupported file '{name}' in pack root.");
            }

            string[] directories = Directory.GetDirectories(root, "*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < directories.Length; i++)
            {
                string name = Path.GetFileName(directories[i]);
                if (name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.Equals(directories[i], movesPath, StringComparison.Ordinal) &&
                    !string.Equals(name, "sprites", StringComparison.Ordinal) &&
                    !string.Equals(name, "audio", StringComparison.Ordinal))
                    throw new InvalidDataException($"Unsupported directory '{name}' in M3 character pack.");
                if (!string.Equals(directories[i], movesPath, StringComparison.Ordinal))
                {
                    RejectReparsePoint(directories[i]);
                    ValidateMediaDirectory(root, directories[i], name == "sprites"
                        ? new[] { ".png" }
                        : new[] { ".ogg", ".wav" }, mediaBudget);
                }
            }

            string[] moveEntries = Directory.GetFileSystemEntries(movesPath);
            for (int i = 0; i < moveEntries.Length; i++)
            {
                string name = Path.GetFileName(moveEntries[i]);
                if (name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (Directory.Exists(moveEntries[i]))
                    throw new InvalidDataException("Nested directories are not supported inside moves.");
                if (!string.Equals(Path.GetExtension(name), ".json", StringComparison.Ordinal))
                    throw new InvalidDataException($"Unsupported move file '{name}'. Only JSON files are allowed.");
            }
        }

        private static void ValidateMediaDirectory(string root, string directory, string[] allowedExtensions,
            MediaBudget budget)
        {
            string[] entries = Directory.GetFileSystemEntries(directory);
            if (entries.Length > MaxMediaFiles * 2 + 64)
                throw new InvalidDataException($"Media folder '{Path.GetFileName(directory)}' exceeds the file limit.");

            for (int i = 0; i < entries.Length; i++)
            {
                string path = entries[i];
                string name = Path.GetFileName(path);
                if (name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (Directory.Exists(path))
                    throw new InvalidDataException("Nested directories are not supported in M3 media folders.");

                EnsureContained(root, path);
                RejectReparsePoint(path);
                string extension = Path.GetExtension(name);
                bool allowed = false;
                for (int extensionIndex = 0; extensionIndex < allowedExtensions.Length; extensionIndex++)
                    if (string.Equals(extension, allowedExtensions[extensionIndex], StringComparison.OrdinalIgnoreCase))
                        allowed = true;
                if (!allowed)
                    throw new InvalidDataException($"Unsupported media file '{name}'.");

                var info = new FileInfo(path);
                if (info.Length < 1 || info.Length > MaxMediaFileBytes)
                    throw new InvalidDataException($"Media file '{name}' must be 1-{MaxMediaFileBytes} bytes.");
                budget.Add(info.Length);
                if (budget.FileCount > MaxMediaFiles || budget.TotalBytes > MaxMediaBytes)
                    throw new InvalidDataException("Pack media exceeds the supported file or byte limit.");
            }
        }

        private static void EnsureContained(string root, string path)
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullPath = Path.GetFullPath(path);
            string prefix = fullRoot + Path.DirectorySeparatorChar;
            StringComparison comparison = Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (!fullPath.StartsWith(prefix, comparison))
                throw new InvalidDataException("Pack file resolves outside its pack directory.");
        }

        private static void RejectReparsePoint(string path)
        {
            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Symbolic links and reparse points are not supported in character packs.");
        }

        private static void ValidateIdentifier(string value, string label)
        {
            ValidateText(value, label, 48);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && c != '-' && c != '_' && c != '.')
                    throw new InvalidDataException($"{label} may contain only ASCII letters, digits, dot, underscore, and hyphen.");
            }
        }

        private static void ValidateSlot(string slot)
        {
            ValidateText(slot, "slot", 12);
            for (int i = 0; i < slot.Length; i++)
            {
                char c = slot[i];
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && c != '.' && c != '_' && c != '-' && c != '+')
                    throw new InvalidDataException("Slot names may contain only ASCII letters, digits, dot, underscore, hyphen, and plus.");
            }
        }

        private static void ValidateText(string value, string label, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
                throw new InvalidDataException($"{label} is empty or exceeds {maxLength} characters.");
            for (int i = 0; i < value.Length; i++)
                if (char.IsControl(value[i]))
                    throw new InvalidDataException($"{label} cannot contain control characters.");
        }

        private static void ValidatePositiveRaw(int value, string name)
        {
            if (value < 1 || value > 32767)
                throw new InvalidDataException($"{name} must be between 1 and 32767 raw units.");
        }

        private static bool IsPackError(Exception exception)
        {
            return exception is IOException ||
                   exception is UnauthorizedAccessException ||
                   exception is SecurityException ||
                   exception is JsonException ||
                   exception is ArgumentException ||
                   exception is InvalidDataException ||
                   exception is OverflowException;
        }

        private sealed class ByteBudget
        {
            private long _total;
            internal void Add(long bytes)
            {
                _total = checked(_total + bytes);
                if (_total > MaxPackBytes)
                    throw new InvalidDataException($"Pack exceeds the {MaxPackBytes}-byte JSON size limit.");
            }
        }

        private sealed class MediaBudget
        {
            internal int FileCount { get; private set; }
            internal long TotalBytes { get; private set; }

            internal void Add(long bytes)
            {
                FileCount = checked(FileCount + 1);
                TotalBytes = checked(TotalBytes + bytes);
            }
        }

        private sealed class PackManifest
        {
            [JsonProperty("id", Required = Required.Always)] public string Id { get; set; }
            [JsonProperty("name", Required = Required.Always)] public string Name { get; set; }
            [JsonProperty("author", Required = Required.Always)] public string Author { get; set; }
            [JsonProperty("formatVersion", Required = Required.Always)] public int FormatVersion { get; set; }
        }

        private sealed class CharacterFile
        {
            [JsonProperty("maxHealth", Required = Required.Always)] public int MaxHealth { get; set; }
            [JsonProperty("movement", Required = Required.Always)] public MovementFile Movement { get; set; }
            [JsonProperty("mobility", Required = Required.Always)] public MobilityFile Mobility { get; set; }
            [JsonProperty("boxes", Required = Required.Always)] public BoxSetFile Boxes { get; set; }
            [JsonProperty("slots", Required = Required.Always)] public SlotFile[] Slots { get; set; }
            [JsonProperty("combo")] public ComboRulesFile Combo { get; set; }
        }

        private sealed class ComboRulesFile
        {
            [JsonProperty("damageScalingPermille")] public int[] DamageScalingPermille { get; set; } =
                new[] { 1000, 1000, 900, 800, 700, 600, 500, 400, 300, 200 };
            [JsonProperty("damageFloorPermille")] public int DamageFloorPermille { get; set; } = 200;
            [JsonProperty("hitstunDecayStepPermille")] public int HitstunDecayStepPermille { get; set; } = 60;
            [JsonProperty("minimumHitstunPermille")] public int MinimumHitstunPermille { get; set; } = 400;
            [JsonProperty("juggleBudget")] public int JuggleBudget { get; set; } = 4;
            [JsonProperty("juggleGravityStepPermille")] public int JuggleGravityStepPermille { get; set; } = 50;
            [JsonProperty("maximumJuggleGravityPermille")] public int MaximumJuggleGravityPermille { get; set; } = 2000;
            [JsonProperty("softKnockdownTicks")] public int SoftKnockdownTicks { get; set; } = 30;
            [JsonProperty("hardKnockdownTicks")] public int HardKnockdownTicks { get; set; } = 45;
            [JsonProperty("quickRiseTicks")] public int QuickRiseTicks { get; set; } = 12;
            [JsonProperty("wakeupTicks")] public int WakeupTicks { get; set; } = 3;
            [JsonProperty("reversalBufferTicks")] public int ReversalBufferTicks { get; set; } = 6;
            [JsonProperty("wakeupThrowInvulnerabilityTicks")] public int WakeupThrowInvulnerabilityTicks { get; set; } = 3;
            [JsonProperty("maxOtgHitsPerCombo")] public int MaxOtgHitsPerCombo { get; set; } = 1;
        }

        private sealed class MovementFile
        {
            [JsonProperty("forwardWalkSpeedRaw", Required = Required.Always)] public int ForwardWalkSpeedRaw { get; set; }
            [JsonProperty("backwardWalkSpeedRaw", Required = Required.Always)] public int BackwardWalkSpeedRaw { get; set; }
            [JsonProperty("groundAccelerationRaw", Required = Required.Always)] public int GroundAccelerationRaw { get; set; }
            [JsonProperty("groundDecelerationRaw", Required = Required.Always)] public int GroundDecelerationRaw { get; set; }
        }

        private sealed class MobilityFile
        {
            [JsonProperty("preJumpTicks", Required = Required.Always)] public int PreJumpTicks { get; set; }
            [JsonProperty("landingTicks", Required = Required.Always)] public int LandingTicks { get; set; }
            [JsonProperty("tapWindow", Required = Required.Always)] public int TapWindow { get; set; }
            [JsonProperty("dashTicks", Required = Required.Always)] public int DashTicks { get; set; }
            [JsonProperty("backDashTicks", Required = Required.Always)] public int BackDashTicks { get; set; }
            [JsonProperty("airDashTicks", Required = Required.Always)] public int AirDashTicks { get; set; }
            [JsonProperty("maxAirDashes", Required = Required.Always)] public int MaxAirDashes { get; set; }
            [JsonProperty("jumpSpeedRaw", Required = Required.Always)] public int JumpSpeedRaw { get; set; }
            [JsonProperty("airSpeedRaw", Required = Required.Always)] public int AirSpeedRaw { get; set; }
            [JsonProperty("gravityRaw", Required = Required.Always)] public int GravityRaw { get; set; }
            [JsonProperty("dashSpeedRaw", Required = Required.Always)] public int DashSpeedRaw { get; set; }
            [JsonProperty("backDashSpeedRaw", Required = Required.Always)] public int BackDashSpeedRaw { get; set; }
            [JsonProperty("airDashSpeedRaw", Required = Required.Always)] public int AirDashSpeedRaw { get; set; }
        }

        private sealed class BoxSetFile
        {
            [JsonProperty("push", Required = Required.Always)] public RectFile Push { get; set; }
            [JsonProperty("hurt", Required = Required.Always)] public RectFile[] Hurt { get; set; }
            [JsonProperty("throw", Required = Required.Always)] public RectFile[] Throw { get; set; }
            [JsonProperty("proximity", Required = Required.Always)] public RectFile Proximity { get; set; }
        }

        private sealed class RectFile
        {
            [JsonProperty("x", Required = Required.Always)] public int X { get; set; }
            [JsonProperty("y", Required = Required.Always)] public int Y { get; set; }
            [JsonProperty("width", Required = Required.Always)] public int Width { get; set; }
            [JsonProperty("height", Required = Required.Always)] public int Height { get; set; }
        }

        private sealed class SlotFile
        {
            [JsonProperty("slot", Required = Required.Always)] public string Slot { get; set; }
            [JsonProperty("moveId", Required = Required.Always)] public string MoveId { get; set; }
        }

        private sealed class MoveFile
        {
            [JsonProperty("id", Required = Required.Always)] public string Id { get; set; }
            [JsonProperty("name", Required = Required.Always)] public string Name { get; set; }
            [JsonProperty("slot", Required = Required.Always)] public string Slot { get; set; }
            [JsonProperty("frames", Required = Required.Always)] public FrameFile Frames { get; set; }
            [JsonProperty("properties", Required = Required.Always)] public MoveProperties Properties { get; set; }
            [JsonProperty("hitboxes", Required = Required.Always)] public HitboxFile[] Hitboxes { get; set; }
            [JsonProperty("type")] public string Type { get; set; } = "Strike";
            [JsonProperty("input")] public InputFile Input { get; set; }
            [JsonProperty("throwTechWindowTicks")] public int ThrowTechWindowTicks { get; set; } = 8;
            [JsonProperty("cancels")] public CancelFile[] Cancels { get; set; }
            [JsonProperty("invulnerability")] public InvulnerabilityFile[] Invulnerability { get; set; }
            [JsonProperty("projectile")] public ProjectileFile Projectile { get; set; }
            [JsonProperty("reversal")] public bool Reversal { get; set; }
        }

        private sealed class InputFile
        {
            [JsonProperty("buttons", Required = Required.Always)] public string[] Buttons { get; set; }
            [JsonProperty("motion")] public string Motion { get; set; } = "None";
            [JsonProperty("motionWindowTicks")] public int MotionWindowTicks { get; set; } = 20;
            [JsonProperty("buttonLeniencyTicks")] public int ButtonLeniencyTicks { get; set; } = 2;
            [JsonProperty("priority")] public int Priority { get; set; }
        }

        private sealed class CancelFile
        {
            [JsonProperty("frameStart", Required = Required.Always)] public int FrameStart { get; set; }
            [JsonProperty("frameEnd", Required = Required.Always)] public int FrameEnd { get; set; }
            [JsonProperty("on", Required = Required.Always)] public string[] On { get; set; }
            [JsonProperty("targetSlots", Required = Required.Always)] public string[] TargetSlots { get; set; }
        }

        private sealed class InvulnerabilityFile
        {
            [JsonProperty("frameStart", Required = Required.Always)] public int FrameStart { get; set; }
            [JsonProperty("frameEnd", Required = Required.Always)] public int FrameEnd { get; set; }
            [JsonProperty("mask", Required = Required.Always)] public string[] Mask { get; set; }
        }

        private sealed class ProjectileFile
        {
            [JsonProperty("spawnFrame", Required = Required.Always)] public int SpawnFrame { get; set; }
            [JsonProperty("spawnXRaw", Required = Required.Always)] public int SpawnXRaw { get; set; }
            [JsonProperty("spawnYRaw", Required = Required.Always)] public int SpawnYRaw { get; set; }
            [JsonProperty("speedRaw", Required = Required.Always)] public int SpeedRaw { get; set; }
            [JsonProperty("lifetimeTicks", Required = Required.Always)] public int LifetimeTicks { get; set; }
        }

        private sealed class FrameFile
        {
            [JsonProperty("startup", Required = Required.Always)] public int Startup { get; set; }
            [JsonProperty("active", Required = Required.Always)] public int Active { get; set; }
            [JsonProperty("recovery", Required = Required.Always)] public int Recovery { get; set; }
        }

        private sealed class MoveProperties
        {
            [JsonProperty("damage", Required = Required.Always)] public int Damage { get; set; }
            [JsonProperty("hitstun", Required = Required.Always)] public int Hitstun { get; set; }
            [JsonProperty("blockstun", Required = Required.Always)] public int Blockstun { get; set; }
            [JsonProperty("hitstop", Required = Required.Always)] public int Hitstop { get; set; }
            [JsonProperty("blockstop", Required = Required.Always)] public int Blockstop { get; set; }
            [JsonProperty("pushbackHit", Required = Required.Always)] public int PushbackHit { get; set; }
            [JsonProperty("pushbackBlock", Required = Required.Always)] public int PushbackBlock { get; set; }
            [JsonProperty("comboScalingPermille")] public int ComboScalingPermille { get; set; } = 1000;
            [JsonProperty("juggleCost")] public int JuggleCost { get; set; } = 1;
            [JsonProperty("knockdown")] public string Knockdown { get; set; } = "None";
            [JsonProperty("launch")] public LaunchFile Launch { get; set; }
            [JsonProperty("canHitKnockdown")] public bool CanHitKnockdown { get; set; }
        }

        private sealed class LaunchFile
        {
            [JsonProperty("velocityXRaw", Required = Required.Always)] public int VelocityXRaw { get; set; }
            [JsonProperty("velocityYRaw", Required = Required.Always)] public int VelocityYRaw { get; set; }
        }

        private sealed class HitboxFile
        {
            [JsonProperty("frameStart", Required = Required.Always)] public int FrameStart { get; set; }
            [JsonProperty("frameEnd", Required = Required.Always)] public int FrameEnd { get; set; }
            [JsonProperty("rect", Required = Required.Always)] public RectFile Rect { get; set; }
            [JsonProperty("priority", Required = Required.Always)] public int Priority { get; set; }
            [JsonProperty("guard", Required = Required.Always)] public string Guard { get; set; }
            [JsonProperty("hitIndex", Required = Required.Always)] public int HitIndex { get; set; }
        }
    }
}
