using Mono.Cecil;
using Mono.Cecil.Cil;

// Inspect the real IL without loading Unity or starting a game.
if (args.Length != 2)
{
    Console.Error.WriteLine("Expected the game's Managed directory and the compiled plugin path. See README.md.");
    return 2;
}

using var game = ModuleDefinition.ReadModule(Path.Combine(args[0], "RoR2.dll"));
using var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetFullPath(args[0]));
using var plugin = ModuleDefinition.ReadModule(args[1], new ReaderParameters { AssemblyResolver = resolver });
var checks = 0;
var failures = 0;
void Check(bool ok, string name)
{
    checks++;
    if (ok) return;
    failures++;
    Console.Error.WriteLine($"FAIL {name}");
}

var entry = plugin.GetType("HallowedPath.Plugin");
Check(entry?.BaseType.FullName == "BepInEx.BaseUnityPlugin", "Plugin base type");
var metadata = entry?.CustomAttributes.SingleOrDefault(a => a.AttributeType.FullName == "BepInEx.BepInPlugin");
Check(metadata?.ConstructorArguments[0].Value as string == "com.icejaw.hallowedpath", "Plugin identifier");
Check(metadata?.ConstructorArguments[2].Value as string == plugin.Assembly.Name.Version.ToString(3), "Plugin version");

var instructions = entry!.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).ToArray();
var callbacks = instructions.Select(i => i.Operand).OfType<MethodReference>()
    .Where(m => m.DeclaringType.Scope.Name == "RoR2").ToArray();
var subscriptions = callbacks.Where(m => m.Name.StartsWith("add_")).ToArray();
Check(subscriptions.Length > 0, "Progression event subscriptions");
foreach (var subscription in subscriptions)
{
    var owner = subscription.DeclaringType.FullName;
    var eventName = subscription.Name[4..];
    var ev = game.GetType(owner)?.Events.SingleOrDefault(e => e.Name == eventName);
    Check(ev?.AddMethod.IsPublic == true && ev.RemoveMethod.IsPublic &&
          ev.EventType.FullName == subscription.Parameters.Single().ParameterType.FullName,
          $"Public event signature {owner}.{eventName}");
    Check(callbacks.Any(m => m.DeclaringType.FullName == owner && m.Name == "remove_" + eventName),
          $"Unsubscribe {owner}.{eventName}");
}

MethodDefinition? Target(string type, string method, params string[] parameters)
{
    var target = game.GetType(type)?.Methods.SingleOrDefault(m => m.Name == method &&
        m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(parameters));
    Check(target?.HasBody == true, $"{type}.{method}");
    return target;
}

Target("RoR2.DLC4CatastropheProvider", "TrySpawnShrineCatastrophe", "RoR2.SceneDirector", "Xoroshiro128Plus");
var overcharge = Target("EntityStates.TeleporterCatastrophe.DLC4.Teleporter.OverchargingState", "OnExit");
var exit = overcharge?.Body.Instructions;
Check(exit?.Any(i => i.OpCode == OpCodes.Ldstr && i.Operand as string == "champrush") == true,
      "Ritual Portal destination assignment");
foreach (var field in new[] { "RoR2.SceneExitController::destinationScene", "RoR2.TeleporterInteraction::isOverCharged" })
{
    Check(exit?.Any(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference f &&
        $"{f.DeclaringType.FullName}::{f.Name}" == field) == true, $"Overcharge writes {field}");
}

// These ordering assumptions determine whether it is safe to reuse the original reward flow.
static bool InOrder(MethodDefinition? method, params string[] references)
{
    if (method?.HasBody != true) return false;
    int index = 0;
    foreach (var i in method.Body.Instructions)
    {
        if (i.Operand is not MemberReference m ||
            $"{m.DeclaringType?.FullName}::{m.Name}" != references[index]) continue;
        if (++index == references.Length) return true;
    }
    return false;
}

// Hex removal has to run after the item mask is populated and before drop tables are built.
Check(InOrder(Target("RoR2.Run", "Start"), "RoR2.Run::OnRuleBookUpdated", "RoR2.Run::BuildDropTable",
        "RoR2.Run::onRunStartGlobal") &&
      InOrder(Target("RoR2.Run", "OnRuleBookUpdated", "RoR2.NetworkRuleBook"),
        "RoR2.RuleBook::GenerateItemMask", "RoR2.Run::onRunSetRuleBookGlobal") &&
      InOrder(Target("RoR2.Run", "BuildDropTable"), "RoR2.ItemMask::Contains", "RoR2.ItemCatalog::GetItemDef",
        "RoR2.ItemDef::get_tier"), "Run item filtering precedes tier selection");
Check(InOrder(entry.Methods.Single(m => m.Name == "OnRulesApplied"), "HallowedPath.Plugin::SupportedRun",
      "HallowedPath.Plugin::IsHex", "RoR2.ItemMask::Remove"), "Restrict item filtering to supported runs and Hexes");
foreach (var method in new[] { "GiveItemPermanent", "GiveItemRented", "GiveItemTemp", "GiveItemChanneled" })
{
    var give = Target("RoR2.Inventory", method, "RoR2.ItemIndex", method == "GiveItemTemp" ? "System.Single" : "System.Int32");
    Check(give?.Parameters[0].Name == "itemIndex", $"Harmony inventory argument for {method}");
}
const string rush = "RoR2.ChampRushMissionController";
Check(InOrder(Target(rush, "TryGiveHexes", "RoR2.CharacterBody"), rush + "::HexItemCoroutine"),
      "Harvester Hex attack");
// The ordinary Reaper's DropCursedItems is unrelated to the arena boss.
// Recheck the reward path if the game adds a direct boss drop in a future update.
var harvesterDeath = Target("EntityStates.ChampRushReaper.DeathState", "OnExit");
Check(InOrder(harvesterDeath, "EntityStates.ChampRushReaper.DeathState::AttemptDeathBehavior",
              "EntityStates.GenericCharacterDeath::OnExit") &&
      !harvesterDeath!.Body.Instructions.Any(i => i.Operand is MethodReference
          { Name: "DropCursedItems" or "CreatePickupDroplet" }),
      "Harvester death has no direct Hallowed drop");
var reward = entry.Methods.Single(m => m.Name == "ReplaceHarvesterShrine");
var markerField = game.GetType(rush).Fields.SingleOrDefault(f => f.Name == "cauldronSpawnPoint");
Check(markerField?.FieldType.FullName == "UnityEngine.Transform" &&
      reward.Parameters.Any(p => p.Name == "___" + markerField.Name && p.ParameterType.FullName == markerField.FieldType.FullName) &&
      InOrder(Target(rush, "SpawnCauldrons"), rush + "::cauldronSpawnPoint", "UnityEngine.Transform::GetChild",
          "RoR2.DirectorPlacementRule::spawnOnTarget", rush + "::cauldronSpawnCard"),
      "Harvester prefix receives the upgraded shrine's placement markers");
Check(InOrder(reward, "HallowedPath.Plugin::get_HexFree", "UnityEngine.Networking.NetworkServer::get_active",
              rush + "::get_reaperSpawned", "HallowedPath.Plugin::rewardedHarvester",
              "RoR2.Run::get_participatingPlayerCount", "RoR2.Run::availableCursedTierDropList",
              "UnityEngine.Transform::GetChild", "UnityEngine.Transform::get_position", "RoR2.Run::bossRewardRng",
              "HallowedPath.Plugin::rewardedHarvester", "Xoroshiro128Plus::NextElementUniform",
              "RoR2.PickupDropletController::CreatePickupDroplet"),
      "Host claims the encounter before rolling Hallowed drops at the shrine marker");
Check(InOrder(Target("RoR2.PickupDropletController", "CreatePickupDroplet",
              "RoR2.GenericPickupController/CreatePickupInfo", "UnityEngine.Vector3", "UnityEngine.Vector3"),
              "UnityEngine.Rigidbody::set_velocity", "UnityEngine.Networking.NetworkServer::Spawn"),
      "The game handles pickup physics and network spawning");
const string progression = "RoR2.DLC4ProgressionController";
Check(InOrder(Target(progression, "HandleTeleporterCompleted", "RoR2.TeleporterInteraction"),
        progression + "::hallowCauldronSpawner") &&
      InOrder(Target(progression, "HandleTeleporterBeginCharging", "RoR2.TeleporterInteraction"),
        progression + "::ShouldSpawnPickupWave", "RoR2.PickupCleaner::CleanupPickupsServer"), "Hex shrine and cleanup hooks");
const string basic = "RoR2.BasicPickupDropTable";
Check(InOrder(Target(basic, "GenerateWeightedSelection", "RoR2.Run"), basic + "::hexWeight") &&
      game.GetType(basic).Fields.Any(f => f.Name == "selector" &&
        f.FieldType.FullName == "WeightedSelection`1<RoR2.UniquePickup>"), "Concept Reliquary selection hook");

var fill = entry.Methods.Single(m => m.Name == "FillReliquary");
Check(InOrder(fill, "HallowedPath.Plugin::get_HexFree", "RoR2.Run::availablePageTierDropList",
              basic + "::PassesFilter") &&
      !fill.Body.Instructions.Any(i => i.Operand is FieldReference { Name: "availableTier1DropList" or "availableTier2DropList" }),
      "Reliquaries use only the run's filtered Page pool");
Check(InOrder(Target("RoR2.ChestBehavior", "Roll"), "RoR2.ChestBehavior::dropTable",
              "RoR2.PickupDropTable::GeneratePickup"), "Chest uses its native pickup roll");
const string book = "RoR2.Items.CursedBookBodyBehavior";
foreach (var (method, reads) in new[] {
    (Target(book, "CanUpgradePickup", "RoR2.GenericPickupController"), 2),
    (Target(book, "GetUpgradePickupTier", "RoR2.GenericPickupController", "RoR2.ItemTierDef&"), 1),
    (Target(book, "AttemptUpgrade", "RoR2.UniquePickup", "RoR2.UniquePickup&"), 2) })
{
    Check(method?.Body.Instructions.Count(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f &&
        f.Name == "previousTier" && f.DeclaringType.FullName == "RoR2.ItemTierDef") == reads,
        $"Dark Alchemy tier reads in {method?.Name}");
}
const string spell = "EntityStates.CursedBook.Spells.UpgradeItem";
Check(InOrder(Target(spell, "OnEnter"), book + "::CanUpgradePickup", book + "::GetUpgradePickupTier",
      book + "::AttemptUpgrade", "RoR2.GenericPickupController::set_pickup",
      "RoR2.GenericPickupController::CreatePickup", spell + "::extraCopies"), "Dark Alchemy uses native extra copies");

const string challenge = "RoR2.Achievements.BasePerSurvivorClearGameHexesAchievement";
Check(game.Types.Count(t => t.BaseType?.FullName == challenge) == 6, "Six survivor Hex challenges");
Target(challenge, "OnBodyRequirementMet");
Target(challenge, "OnBodyRequirementBroken");
Target(challenge, "OnClientGameOverGlobal", "RoR2.Run", "RoR2.RunReport");
const string bossDeath = "EntityStates.Missions.ProvidenceBossEncounter.BossDeath";
Check(InOrder(Target(bossDeath, "OnEnter"), bossDeath + "::onProvidenceDefeatedServer") &&
      InOrder(entry.Methods.Single(m => m.Name == "CompleteHexChallenges"), "HallowedPath.Plugin::get_HexFree",
        "RoR2.SceneCatalog::GetSceneDefForCurrentScene", "RoR2.Achievements.BaseAchievement::Grant"),
      "Challenge completion on Providence defeat in a supported run");
Check(Target("RoR2.Language", "GetLocalizedStringByToken", "System.String")?.Parameters[0].Name == "token",
      "Harmony language argument");

// The availability postfix runs after lazy card resolution and before either weight pass.
const string selection = "RoR2.DirectorCardCategorySelection";
Check(InOrder(Target("RoR2.DirectorCard", "IsAvailable"), "RoR2.DirectorCard::spawnCardReference",
              "RoR2.DirectorCard::spawnCard") &&
      InOrder(Target(selection, "SumAllWeightsInCategory", selection + "/Category"), "RoR2.DirectorCard::IsAvailable") &&
      InOrder(Target(selection, "GenerateDirectorCardWeightedSelection"), selection + "::SumAllWeightsInCategory",
              "RoR2.DirectorCard::IsAvailable"), "Both director passes respect Compulsion and Reliquary exclusions");
var interactables = entry.Methods.Single(m => m.Name == "FilterInteractables");
Check(interactables.Body.Instructions.Any(i => i.Operand as string == "iscHollowChest") &&
      InOrder(interactables, "HallowedPath.Plugin::get_HexFree", "RoR2.Run::IsKeyItemAvailable",
              "RoR2.Run::availablePageTierDropList"), "Suppress empty Reliquaries when the book or Pages are unavailable");
var scale = entry.Methods.Single(m => m.Name == "ScaleReliquaryWeight");
Check(InOrder(scale, "HallowedPath.Plugin::get_HostTrial", "RoR2.DirectorCard::spawnCard",
              "RoR2.SceneCatalog::GetSceneDefForCurrentScene", "HallowedPath.Plugin::IsHallowedScene") &&
      scale.Body.Instructions.Any(i => i.Operand as string == "iscHollowChest") &&
      scale.Body.Instructions.All(i => i.OpCode != OpCodes.Stfld),
      "Host adjusts only the local Reliquary weight without writing shared card fields");
Check(scale.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_R4 && i.Operand is 0.25f &&
          i.Next.OpCode == OpCodes.Stind_R4),
      "Ordinary Reliquary weight is a final 0.25, independent of the category weight");
Check(InOrder(Target("RoR2.SceneDirector", "Start"), "RoR2.SceneInfo::get_instance", "RoR2.SceneDirector::PopulateScene") &&
      InOrder(Target("RoR2.SceneDirector", "PopulateScene"), "RoR2.SceneDirector::SelectCard",
          "RoR2.DirectorCard::IsAvailable", "RoR2.SceneDirector::set_interactableCredit",
          "RoR2.DirectorCore::TrySpawnObject"),
      "Director checks availability on each draw before charging for the spawn");
Check(InOrder(entry.Methods.Single(m => m.Name == "OnSpawned"), "RoR2.SpawnCard/SpawnResult::spawnedInstance",
          "HallowedPath.Plugin::trialEnabled", "HallowedPath.Plugin::IsHallowedScene",
          "RoR2.SceneInfo::get_instance", "HallowedPath.Plugin::reliquaryScene") &&
      InOrder(interactables, "HallowedPath.Plugin::get_HostTrial", "HallowedPath.Plugin::reliquaryScene",
          "RoR2.SceneInfo::get_instance", "HallowedPath.Plugin::get_HexFree") &&
      InOrder(entry.Methods.Single(m => m.Name == "ResetTrial"), "HallowedPath.Plugin::reliquaryScene"),
      "Track successful ordinary placements by scene instance independently of Hex removal");
Check(InOrder(game.GetType(selection).Methods.Single(m => m.Name == "GenerateDirectorCardWeightedSelection"),
              selection + "::SumAllWeightsInCategory", "RoR2.DirectorCard::selectionWeight", selection + "::calcCardWeight",
              selection + "/CalcCardWeight::Invoke"), "Adjust Reliquary frequency after category normalization");
const string spawner = "RoR2.InstantiatePrefabBehavior";
Check(InOrder(Target(spawner, "Start"), spawner + "::instantiateOnStart", spawner + "::InstantiatePrefab") &&
      InOrder(Target(spawner, "InstantiatePrefab"), spawner + "::InstantiatePrefabInternal",
              "UnityEngine.Networking.NetworkServer::Spawn"), "Ritual Gong automatic and delayed spawn paths");
var gong = entry.Methods.Single(m => m.Name == "HideRitualGong");
Check(entry.Methods.Single(m => m.Name == "InstallBazaarGong").Body.Instructions.Count(i =>
          i.OpCode == OpCodes.Ldstr && i.Operand as string == gong.Name) == 2 &&
      InOrder(gong, "HallowedPath.Plugin::trialEnabled", spawner + "::prefab", "UnityEngine.GameObject::SetActive") &&
      gong.Body.Instructions.Any(i => i.Operand is GenericInstanceMethod get && get.Name == "GetComponent" &&
          get.GenericArguments.Single().FullName == "RoR2.TrialGongInteraction") &&
      !InOrder(gong, "UnityEngine.Networking.NetworkServer::get_active"),
      "Both hooks suppress only Ritual Gong spawners on every peer");
var area = entry.Methods.Single(m => m.Name == "BazaarGongArea");
Check(InOrder(area, "UnityEngine.Transform::get_parent", "UnityEngine.Object::get_name",
              "UnityEngine.Transform::get_parent", "UnityEngine.Object::get_name") &&
      area.Body.Instructions.Any(i => i.Operand as string == "ConditionalArea") &&
      area.Body.Instructions.Any(i => i.Operand as string == "HOLDER: TrialGong"),
      "Only the Bazaar gong's dedicated scenery group can replace the spawner");
Check(InOrder(gong, "HallowedPath.Plugin::get_InBazaar", "HallowedPath.Plugin::BazaarGongArea", "HallowedPath.Plugin::bazaarGong",
              "UnityEngine.GameObject::SetActive") &&
      InOrder(entry.Methods.Single(m => m.Name == "ConfigureBazaarGong"), "HallowedPath.Plugin::BazaarGongArea",
              "UnityEngine.GameObject::SetActive", "UnityEngine.Networking.NetworkServer::get_active"),
      "Both guest initialization orders synchronize scenery with the networked gong");
var spawnGong = entry.NestedTypes.Single(t => t.Name.StartsWith("<SpawnBazaarGong>"))
    .Methods.Single(m => m.Name == "MoveNext");
Check(InOrder(spawnGong, "HallowedPath.Plugin::BazaarGongArea", "UnityEngine.GameObject::SetActive", spawner + "::InstantiatePrefab",
              "HallowedPath.Plugin::BazaarGongArea", "UnityEngine.GameObject::SetActive"),
      "Host restores the full platform before spawning and hides it on failure");
const string interaction = "RoR2.TrialGongInteraction";
const string gongStates = "EntityStates.Interactables.TrialGong.";
Check(InOrder(Target(interaction, "Awake"), interaction + "::set_gongStateMachine") &&
      InOrder(Target("RoR2.EntityStateMachine", "Start"), "RoR2.EntityStateMachine::initialStateType"),
      "Gong initial state can be configured after Awake and before Start");
Check(Target(interaction, "GetInteractability", "RoR2.Interactor")?.Parameters[0].Name == "activator" &&
      InOrder(Target(interaction, "OnIncomingDamageServer", "RoR2.DamageInfo"),
              "RoR2.DamageTypeCombo::get_IsDamageSourceSkillBased", "RoR2.DamageInfo::damage",
              "RoR2.HealthComponent::get_fullHealth", interaction + "::minHealthCoefficientForInteraction",
              interaction + "::GetInteractability", gongStates + "BaseTrialGongState::OnStruck"),
      "Skill hits pass the damage threshold and interaction checks before ringing");
var setupGong = entry.Methods.Single(m => m.Name == "ConfigureBazaarGong");
Check(!instructions.Any(i => i.OpCode == OpCodes.Stfld &&
      i.Operand is FieldReference { Name: "minHealthCoefficientForInteraction" } field &&
      field.DeclaringType.FullName == interaction),
      "Leave the vanilla gong damage threshold unchanged");
Check(InOrder(Target(interaction, "OnInteractionBegin", "RoR2.Interactor"), "RoR2.HealthComponent::get_fullHealth",
              interaction + "::minHealthCoefficientForInteraction", "RoR2.DamageInfo::damage",
              "RoR2.HealthComponent::TakeDamage"), "Interact generates damage from the same positive threshold");
Check(InOrder(Target(gongStates + "GongWaitForInteraction", "OnStruck", "RoR2.DamageInfo"),
              gongStates + "GongRungState::.ctor", "RoR2.EntityStateMachine::SetNextState"), "A strike rings the gong");
Target(gongStates + "GongWaitForInteraction", "GetContextString", "RoR2.Interactor");
Check(InOrder(Target(gongStates + "GongRungState", "OnEnter"),
              interaction + "::portalSpawnCard", interaction + "::portalSpawnCardDanger",
              interaction + "::get_destinationSceneServer", "RoR2.DirectorCore::TrySpawnObject",
              "RoR2.SceneExitController::destinationScene", "RoR2.SceneExitController::useRunNextStageScene",
              interaction + "::set_portalConsumedServer"), "Native gong spawns one portal with an explicit target");
var configureAudio = entry.Methods.Single(m => m.Name == "ConfigureGongAudio");
var playGong = entry.Methods.Single(m => m.Name == "PlayBazaarGong");
Check(InOrder(setupGong, "HallowedPath.Plugin::get_InBazaar",
              "HallowedPath.Plugin::ConfigureGongAudio", "UnityEngine.Networking.NetworkServer::get_active") &&
      InOrder(configureAudio, interaction + "::heavyStruckSound", "HallowedPath.Plugin::stockGongEvent",
              "System.String::Empty", interaction + "::heavyStruckSound"),
      "Save the stock heavy hit and suppress it while waiting for activation");
const string ring = "Play_icejaw_HallowedPath_Gong";
static bool UsesEvent(MethodDefinition method, string sound) =>
    method.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && i.Operand as string == sound);
Check(UsesEvent(configureAudio, ring + "_Light") &&
      InOrder(configureAudio, "HallowedPath.Plugin::LoadGongBank", "HallowedPath.Plugin::gongBank",
              interaction + "::lightStruckSound"), "Use the light impact only with a loaded bank");
Check(UsesEvent(playGong, ring + "_Heavy") && UsesEvent(playGong, ring) &&
      InOrder(playGong, "HallowedPath.Plugin::gongPlayed", "HallowedPath.Plugin::gongBank",
              interaction + "::heavyStruckSound", "RoR2.Util::PlaySound"),
      "Enable the short heavy impact only on activation, retaining the stock fallback");
var damageSound = Target(interaction, "OnIncomingDamageServer", "RoR2.DamageInfo");
Check(InOrder(damageSound, interaction + "::minHealthCoefficientForInteraction",
              interaction + "::heavyStruckSound", "RoR2.Util::PlaySound",
              interaction + "::lightStruckSound", "RoR2.Util::PlaySound", interaction + "::GetInteractability") &&
      damageSound!.Body.Instructions.Count(i => i.Operand is MethodReference m &&
          m.FullName == "System.UInt32 RoR2.Util::PlaySound(System.String,UnityEngine.GameObject)") == 2,
      "Both native impact calls use the expected signature before interaction");
var impact = entry.Methods.Single(m => m.Name == "PlayGongImpact");
Check(UsesEvent(impact, ring + "_Light") && UsesEvent(impact, ring + "_Heavy") &&
      InOrder(impact, "HallowedPath.Plugin::bazaarGong", "UnityEngine.Time::get_realtimeSinceStartupAsDouble",
              "HallowedPath.Plugin::nextGongImpactTime", "HallowedPath.Plugin::nextGongImpactTime",
              "RoR2.RoR2Application::get_isInSinglePlayer",
              "RoR2.Audio.NetworkSoundEventCatalog::FindNetworkSoundEventIndex",
              "RoR2.Audio.EntitySoundManager::EmitSoundServer", "RoR2.Util::PlaySound") &&
      impact.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_R8 && i.Operand is 0.150d),
      "Apply one 150 ms impact cooldown before solo or network playback");
Check(InOrder(configureAudio, "HallowedPath.Plugin::nextGongImpactTime") &&
      InOrder(playGong, "HallowedPath.Plugin::nextGongImpactTime", "RoR2.Util::PlaySound") &&
      !playGong.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldfld &&
          i.Operand is FieldReference { Name: "nextGongImpactTime" }),
      "Reset on each gong and let activation start a fresh cooldown without waiting for it");
Check(InOrder(Target("RoR2.EntityStateMachine", "SetState", "EntityStates.EntityState"),
              "EntityStates.EntityState::OnEnter", "RoR2.NetworkStateMachine::SendSetEntityState") &&
      entry.Methods.Single(m => m.Name == "InstallBazaarGong").Body.Instructions.Any(i => i.Operand as string == playGong.Name) &&
      InOrder(playGong, interaction + "::get_gongStateMachine", "HallowedPath.Plugin::gongPlayed",
              "HallowedPath.Plugin::gongPlayed", "RoR2.Util::PlaySound"),
      "Play once on replicated gong activation and guard before posting audio");
var bank = plugin.Resources.OfType<EmbeddedResource>().Single(r => r.Name == "HallowedPath.BazaarGong.bnk").GetResourceData();
Check(InOrder(entry.Methods.Single(m => m.Name == "LoadGongBank"),
              "AkSoundEngine::LoadBankMemoryCopy", "System.Runtime.InteropServices.GCHandle::Free") &&
      InOrder(entry.Methods.Single(m => m.Name == "OnDestroy"), "HallowedPath.Plugin::ReleaseGongBank"),
      "Embedded Wwise bank follows plugin lifetime");
uint BankId(string name) => name.ToLowerInvariant().Aggregate(2166136261u, (hash, ch) => unchecked(hash * 16777619u) ^ ch);
uint U32(int offset) => BitConverter.ToUInt32(bank, offset);
int NextChunk(int offset) => checked(offset + 8 + (int)U32(offset + 4));
int didx = NextChunk(0), bankData = NextChunk(didx), hirc = NextChunk(bankData);
Check(bank.AsSpan().StartsWith("BKHD"u8) && U32(8) == 150 &&
      bank.AsSpan(didx).StartsWith("DIDX"u8) && U32(didx + 4) == 36 &&
      bank.AsSpan(bankData).StartsWith("DATA"u8) && bank.AsSpan(hirc).StartsWith("HIRC"u8) &&
      U32(hirc + 8) == 9 && NextChunk(hirc) == bank.Length, "Three Wwise sources, actions and events");
int record = hirc + 12, mediaEntry = didx + 8;
foreach (var (sound, frames, gain) in new[] { (ring, 285120, 5f), (ring + "_Light", 42240, 0f), (ring + "_Heavy", 79200, 0f) })
{
    int source = record;
    int action = checked(source + 5 + (int)U32(source + 1));
    int evt = checked(action + 5 + (int)U32(action + 1));
    int wem = checked(bankData + 8 + (int)U32(mediaEntry + 4));
    Check(wem % 16 == 0 && bank.AsSpan(wem).StartsWith("RIFF"u8) &&
          U32(wem + 48) == frames * 4 && U32(mediaEntry + 8) == 52 + frames * 4 &&
          bank[source] == 2 && U32(source + 14) == U32(mediaEntry) &&
          BitConverter.ToSingle(bank, source + 38) == gain &&
          bank[action] == 3 && U32(action + 11) == U32(source + 5) &&
          bank[evt] == 4 && U32(evt + 5) == BankId(sound) && U32(evt + 10) == U32(action + 5),
          $"Aligned PCM and correct gain, source and action for {sound}");
    record = checked(evt + 5 + (int)U32(evt + 1));
    mediaEntry += 12;
}
Check(InOrder(entry.Methods.Single(m => m.Name == "PrepareGongPortal"), "HallowedPath.Plugin::get_HostTrial",
              "HallowedPath.Plugin::get_InBazaar", interaction + "::portalSpawnCardDanger",
              interaction + "::portalSpawnCard", interaction + "::set_destinationSceneServer"),
      "Both gong variants open the host's Ritual Portal");
Check(InOrder(entry.Methods.Single(m => m.Name == "OnSpawned"), "HallowedPath.TrialRoute::get_InBazaar",
              interaction + "::portalSpawnCard", "HallowedPath.Plugin::ritualPortal",
              "RoR2.SceneExitController::doNotIncrementStageNumber"), "Gong exit preserves the Bazaar clear count");
const string descent = "RoR2.ShrineCatastropheBehavior";
Check(InOrder(Target(descent, "Awake"), descent + "::purchaseInteraction") &&
      InOrder(Target(descent, "ActivateMajorCatastrophe", "RoR2.Interactor"),
              descent + "::symbolTransform", "UnityEngine.GameObject::SetActive"), "Descent owns activation and symbol");
Check(InOrder(entry.Methods.Single(m => m.Name == "ApplyDescentVisuals"),
              "RoR2.Highlight::SetTargetRendererList", descent + "::symbolTransform",
              "UnityEngine.Transform::set_position", "UnityEngine.Renderer::set_enabled"),
      "Retarget highlights and move the original symbol before hiding the old mesh");
Check(!callbacks.Any(m => m.Name == "BeginCompulsionQuest"), "No Compulsion quest activation");

// Managed-only installations can still run the IL checks.
var catalog = Path.Combine(args[0], "..", "StreamingAssets", "aa", "catalog.json");
if (File.Exists(catalog))
{
    using var data = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(catalog));
    var keys = data.RootElement.GetProperty("m_KeyDataString").GetBytesFromBase64();
    var key = (string)entry.Fields.Single(f => f.Name == "CompulsionKey").Constant;
    var bytes = System.Text.Encoding.UTF8.GetBytes(key);
    Check(keys.AsSpan().IndexOf(BitConverter.GetBytes(bytes.Length).Concat(bytes).ToArray()) >= 0,
          "Compulsion prefab address in the installed game catalog");
}

Check(InOrder(Target(descent, "OnEnable"), "RoR2.InstanceTracker::Add"), "Descent enable hook");
Check(!InOrder(entry.Methods.Single(m => m.Name == "ResetTrial"), "HallowedPath.Plugin::ReleaseDescentVisuals") &&
      InOrder(entry.Methods.Single(m => m.Name == "OnDestroy"), "HallowedPath.Plugin::ReleaseDescentVisuals"),
      "Donor remains available across runs and releases on plugin unload");
Check(InOrder(Target("RoR2.BossGroup", "OnDefeatedServer"), "RoR2.BossGroup::DropRewards",
              "RoR2.BossGroup::onBossGroupDefeatedServer"), "Boss defeat follows rewards");
Check(InOrder(Target("RoR2.SolusWebMissionController", "SpawnExitPortal"),
              "RoR2.SolusWebMissionController::EscapePortalPos", "RoR2.SolusWebMissionController::SpawnPortal"),
      "Solus victory spawns the ordinary exit");
var solusExit = entry.Methods.Single(m => m.Name == "OnSolusExit");
Check(solusExit.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_R4 && i.Operand is 14f &&
      i.Next?.Operand is MethodReference { Name: "QueueShortcut" }),
      "Logbook portal uses its own 14-second delay");
Check(InOrder(Target("RoR2.ShopTerminalBehavior", "Start"), "RoR2.ShopTerminalBehavior::GenerateNewPickupServer"),
      "Dedicated page shop can be disabled before generation");
var createShortcut = entry.Methods.Single(m => m.Name == "CreateShortcut");
Check(InOrder(createShortcut, "RoR2.Run::nextStageScene",
              "RoR2.CursedBookSacrificeZone::instanceList", "RoR2.SpawnCard::DoSpawn",
              "RoR2.SceneExitController::destinationScene"), "Save return and resolve location before creating shortcut");
var ritualComplete = entry.Methods.Single(m => m.Name == "OnRitualComplete");
Check(InOrder(ritualComplete, "RoR2.ChampRushOrbController::OpenPortal", "HallowedPath.BossRoute::FinishHarvester"),
      "Harvester victory requests the door sequence before offering the route choice");
Check(!InOrder(createShortcut, "RoR2.Chat::SendBroadcastChat") && !InOrder(ritualComplete, "RoR2.Chat::SendBroadcastChat"),
      "Boss shortcuts and the Harvester door open without chat announcements");
var wakeRoll = Target(progression, "TrySpawnWake", "RoR2.SceneDirector");
Check(InOrder(Target(progression, "OnPrePopulateSceneServer", "RoR2.SceneDirector"),
              progression + "::isWakeAllowed", progression + "::TrySpawnWake") &&
      InOrder(wakeRoll, progression + "::hasWakeSpawned", "RoR2.WakeSpawnPoint::get_readOnlyInstancesList",
              progression + "::wakeSpawnChancePerStage", progression + "::wakeSpawnCard",
              "RoR2.DirectorCore::TrySpawnObject", progression + "::hasWakeSpawned",
              progression + "::lastSpawnedWakeLoopIndex"), "Native Wake roll and loop bookkeeping");
Check(InOrder(entry.Methods.Single(m => m.Name == "IsHallowedScene"), "RoR2.SceneDef::requiredExpansion",
              "RoR2.DLC4Content::DLC4", "HallowedPath.TrialRoute::IsHallowedStage") &&
      InOrder(entry.Methods.Single(m => m.Name == "AllowWake"), "HallowedPath.Plugin::get_HostTrial",
              "RoR2.SceneCatalog::GetSceneDefForCurrentScene", "HallowedPath.Plugin::IsHallowedScene"),
      "Native Wake rolls use the same DLC4 stage classification as Reliquaries");
var wakeHook = entry.Methods.Single(m => m.Name == "EnsureBranchWake");
Check(wakeRoll?.Parameters.Single().Name == "director" &&
      wakeHook.Parameters.Count(p => p.Name.StartsWith("___") && game.GetType(progression).Fields.Any(f =>
          f.Name == p.Name[3..] && p.ParameterType.FullName == f.FieldType.FullName + "&")) == 2,
      "Wake postfix matches the native director argument and both loop fields");
Check(InOrder(Target("RoR2.WakeController", "OnEnable"), "RoR2.WakeController::set_instance") &&
      InOrder(Target("RoR2.WakeController", "Start"), "RoR2.WakeController::ChooseSpawnPoint",
              "RoR2.WakeController::RollMainReward"), "Wake registers before selecting a map point and reward");
Check(InOrder(wakeHook, "HallowedPath.Plugin::get_HostTrial", "RoR2.Run::get_stageClearCountInCurrentLoop",
              "HallowedPath.TrialRoute::IsBranch", "RoR2.WakeController::get_instance",
              progression + "::wakeSpawnCard", "RoR2.DirectorCore::TrySpawnObject"),
      "Check host, stage, branch and existing Wake before placing an altar");
const string wake = "RoR2.WakeController";
const string zone = "RoR2.HoldoutZoneController";
var deposit = Target("RoR2.WakeDonationController", "DonatePeaceFlowersServer", "RoR2.Interactor");
var flowers = Target(wake, "AddPeaceFlowers", "System.Int32");
var advance = entry.Methods.Single(m => m.Name == "AdvanceWake");
Check(InOrder(deposit, "RoR2.WakeDonationController::donationLimit", "UnityEngine.Mathf::Min",
              wake + "::AddPeaceFlowers", "RoR2.Inventory::RemoveItemRented") &&
      InOrder(flowers, wake + "::get_flowersDonated", wake + "::set_flowersDonated"),
      "Conduit records the accepted flower count after applying its donation limit");
Check(flowers?.Parameters.Single().Name == "count" &&
      advance.Parameters.Any(p => p.Name == "___holdoutZoneController" && p.ParameterType.FullName == zone) &&
      InOrder(Target(wake, "get_progress01"), wake + "::holdoutZoneController", zone + "::get_charge"),
      "Donation hook uses the same holdout as the Wake objective");
Check(advance.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_R4 && i.Operand is 10f) &&
      advance.Body.Instructions.Count(i => i.OpCode == OpCodes.Mul) == 2 &&
      advance.Body.Instructions.Any(i => i.OpCode == OpCodes.Add),
      "Donation adds ten seconds of the current rate per accepted flower to existing progress");
Check(InOrder(advance, "HallowedPath.Plugin::get_HostTrial", wake + "::get_missionStatus",
              zone + "::get_currentChargeRateServer", zone + "::get_charge", zone + "::RaiseCharge") &&
      advance.Body.Instructions.Count(i => i.Operand is MethodReference { Name: "RaiseCharge" }) == 1 &&
      !InOrder(advance, zone + "::FullyChargeHoldoutZone"),
      "Only the host advances the active Wake once per donation without forcing completion");
Check(InOrder(Target(zone, "RaiseCharge", "System.Single"), zone + "::maxCharge", zone + "::get_charge",
              "UnityEngine.Mathf::Max", "UnityEngine.Mathf::Min", zone + "::set_charge") &&
      InOrder(Target(zone, "set_charge", "System.Single"), zone + "::set_Network_charge"),
      "RaiseCharge clamps the absolute target and updates the networked meter");
const string provider = "RoR2.DLC4CatastropheProvider";
const string teleporterStates = "EntityStates.TeleporterCatastrophe.DLC4.Teleporter.";
Check(InOrder(Target("RoR2.DLC4ProgressionController", "TrySpawnShrineCatastrophe", "RoR2.SceneDirector"),
              "RoR2.SceneDirector::teleporterSpawnCard", provider + "::TrySpawnShrineCatastrophe"),
      "Shrine placement hook receives the teleporter director");
Check(InOrder(Target("RoR2.ShrineCatastropheBehavior", "ActivateMajorCatastrophe", "RoR2.Interactor"),
              provider + "::EnableMajorCatastrophe"), "Shrine arms the native trial before rewards");
Check(InOrder(Target(provider, "HandleLesserCatastrophesServer", "RoR2.TeleporterInteraction/BaseTeleporterState"),
              provider + "::SpawnLesserCatastrophesServer") &&
      InOrder(Target(provider, "SpawnLesserCatastrophesServer", "System.Int32", "System.Boolean"),
              provider + "::lesserCatastrophe", "UnityEngine.Networking.NetworkServer::Spawn",
              provider + "::catastrophesSpawnedThisRun"), "Lesser Catastrophe spawn and counter use a separate hook");
var lesser = entry.Methods.Single(m => m.Name == "AllowLesserCatastrophes");
Check(InOrder(lesser, "HallowedPath.Plugin::get_HostTrial") &&
      !lesser.Body.Instructions.Any(i => i.Operand is MemberReference m && m.DeclaringType?.FullName == "HallowedPath.TrialRoute"),
      "Lesser Catastrophe suppression is independent of shrine and branch state");
Target("RoR2.Run", "PickNextStageScene", "WeightedSelection`1<RoR2.SceneDef>");
Check(!instructions.Any(i => i.Operand as string == "SetUpSeerStations") &&
      InOrder(Target("RoR2.SeerStationController", "SetRunNextStageToTarget"),
              "RoR2.SceneExitController::destinationScene", "RoR2.SceneExitController::useRunNextStageScene"),
      "Seers retain native selection and set the regular exit's destination");
Check(InOrder(Target("RoR2.DLC4ProgressionController", "RewardAllPlayersPages", "RoR2.TeamIndex"),
              "RoR2.Inventory::get_keyItem", "RoR2.DLC4ProgressionController::SpawnPageReward",
              "RoR2.DLC4BookManagerServer::CanSpawnBook"), "Native Page reward checks for existing books");
Check(InOrder(Target("RoR2.EntityStateMachine", "SetState", "EntityStates.EntityState"),
              "EntityStates.EntityState::OnExit", "RoR2.EntityStateMachine::set_state", "EntityStates.EntityState::OnEnter"),
      "The old overcharge state is visible throughout portal creation");
Check(InOrder(overcharge, teleporterStates + "OverchargingState::portalSpawnCard", "RoR2.DirectorCore::TrySpawnObject",
              "RoR2.SceneExitController::destinationScene", "RoR2.TeleporterInteraction::isOverCharged",
              teleporterStates + "OverchargingState::OverchargingStateChange"), "Trial event runs after vanilla portal setup");
Check(!InOrder(entry.Methods.Single(m => m.Name == "PortalUnavailable"), "RoR2.Chat::SendBroadcastChat"),
      "A missing portal leaves the charged teleporter available without a chat prompt");
const string ritualAnnouncement = "PORTAL_CHAMP_RUSH_SPAWN";
var charged = entry.Methods.Single(m => m.Name == "OnTeleporterCharged");
Check(exit?.Any(i => i.Operand as string == ritualAnnouncement) == true &&
      InOrder(overcharge, "RoR2.Chat::SendBroadcastChat", teleporterStates + "OverchargingState::OverchargingStateChange") &&
      !InOrder(entry.Methods.Single(m => m.Name == "BindRitualPortal"), "RoR2.Chat::SendBroadcastChat"),
      "Stage 2 uses the game's existing Ritual Portal announcement");
Check(charged.Body.Instructions.Any(i => i.Operand as string == ritualAnnouncement) &&
      InOrder(charged, "HallowedPath.Plugin::BindRitualPortal", "RoR2.Chat::SendBroadcastChat"),
      "Later Ritual Portals use the game's localized announcement after binding");
Check(InOrder(Target(teleporterStates + "ChargedState", "OnEnter"), "RoR2.TeleporterInteraction/ChargedState::OnEnter",
              "RoR2.Util::KarmaEventTrigger", teleporterStates + "ChargedState::isConduitCanyon",
              teleporterStates + "ChargedState::sacrificeZonePrefab"), "Conduit branch keeps rewards and bypasses lockout");
Check(InOrder(Target(teleporterStates + "ChargedState", "GetInteractability", "RoR2.Interactor"),
              teleporterStates + "ChargedState::isConduitCanyon"), "Teleporter is usable on the Conduit branch");
Check(!instructions.Any(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference f &&
          f.DeclaringType.FullName == "RoR2.Run" && f.Name == "nextStageScene"),
      "Progression never overwrites the ordinary teleporter destination");

var complete = Target("RoR2.ChampRushMissionController", "CompleteReaperFight");
Check(InOrder(complete, rush + "::SpawnCauldrons", rush + "::set_NetworkcompletionStatus",
              "RoR2.PortalSpawner::AttemptSpawnPortalServer",
              "RoR2.ChampRushMissionController::onRitualCompletedWithReaperServer"),
      "Mortal Portal attempt precedes the Harvester completion callback");
var status = game.GetType(rush)?.Properties.SingleOrDefault(p => p.Name == "NetworkcompletionStatus");
Check(status?.SetMethod?.IsPublic == true && status.PropertyType.Resolve().Fields.Any(f => f.Name == "Bonus") &&
      InOrder(status.SetMethod, "UnityEngine.Networking.NetworkBehaviour::SetSyncVarEnum"),
      "The host can replicate the Bonus completion status");
Check(Target(rush + "/ChampRushExitBonus", ".ctor")?.Body.Instructions.Any(i =>
      i.Operand as string == "OBJECTIVE_CHAMPRUSH_EXIT2") == true, "Bonus uses the localized alternate exit objective");
var objective = entry.Methods.Single(m => m.Name == "ShowHarvesterExitObjective");
Check(InOrder(ritualComplete, "UnityEngine.Networking.NetworkServer::get_active",
              "HallowedPath.Plugin::ShowHarvesterExitObjective", "RoR2.ChampRushOrbController::OpenPortal") &&
      objective.Body.Instructions.Any(i => i.Operand as string == "NetworkcompletionStatus") &&
      objective.Body.Instructions.Any(i => i.Operand as string == "Bonus") &&
      InOrder(objective, "System.Enum::Parse", "System.Reflection.PropertyInfo::SetValue"),
      "Harvester victory selects the alternate objective before the optional door sequence");
Check(!instructions.Any(i => i.Operand as string == "HasCollectedBook" ||
      i.Operand is MethodReference { Name: "HasCollectedBook" }), "Keep the global book check untouched");
var open = Target("RoR2.ChampRushOrbController", "OpenPortal", "System.Boolean");
Check(InOrder(open, "EntityStates.ChampRush.SpawnOrb.FinishOpenDoor::.ctor",
             "RoR2.EntityStateMachine::SetNextState"), "Orb dispatches the open-door state");
var door = Target("EntityStates.ChampRush.ChampRushDoorState", "EnableDoor");
Check(InOrder(door, "UnityEngine.GameObject::SetActive", "RoR2.GenericInteraction::set_Networkinteractability"),
      "Native sequence removes collision and enables the portal");
var death = Target("EntityStates.Missions.ProvidenceBossEncounter.BossDeath", "FixedUpdate");
Check(InOrder(death, "EntityStates.Missions.ProvidenceBossEncounter.EncounterFinished::.ctor"),
      "Providence death transitions to the exit state");
var victory = Target("EntityStates.Missions.ProvidenceBossEncounter.EncounterFinished", "OnEnter");
Check(InOrder(victory, "EntityStates.Missions.ProvidenceBossEncounter.EncounterFinished::PopulateOptions",
              "EntityStates.Missions.ProvidenceBossEncounter.EncounterFinished::teleporterCard",
              "RoR2.SpawnCard::DoSpawn", "RoR2.Run::SetEventFlag"),
      "Victory creates reward options, spawns the configured card, then sets the completion flag");
Check(InOrder(Target("RoR2.SceneExitController", "Begin"),
              "RoR2.SceneExitController::TryDetermineDestinationScene", "RoR2.SceneExitController::destinationScene",
              "RoR2.SceneExitController::BeginStagePreload", "RoR2.SceneExitController::SetState"),
      "SceneExitController resolves the destination before preload and the exit callback");
Check(InOrder(Target("RoR2.SceneExitController", "ModifyAdvanceStage", "RoR2.Run/ModifyAdvanceStageArgs&"),
              "RoR2.SceneExitController::doNotIncrementStageNumber"), "Exit controls stage count");
var spawn = Target("RoR2.SpawnCard", "DoSpawn", "UnityEngine.Vector3", "UnityEngine.Quaternion", "RoR2.DirectorSpawnRequest");
Check(InOrder(spawn, "RoR2.SpawnCard::Spawn", "RoR2.SpawnCard::onSpawnedServerGlobal"),
      "Spawn hook receives the created portal");
// Local test commands share host checks and use native stage travel.
const string commands = "HallowedPath.DebugCommands";
Check(plugin.Assembly.CustomAttributes.Any(a => a.AttributeType.FullName == "HG.Reflection.SearchableAttribute/OptInAttribute"),
      "Native console scans this assembly");
MethodDefinition? LocalCommand(string method, string name)
{
    var command = plugin.GetType(commands)?.Methods.SingleOrDefault(m => m.Name == method);
    var registration = command?.CustomAttributes.SingleOrDefault(a => a.AttributeType.FullName == "RoR2.ConCommandAttribute");
    Check(command is { IsStatic: true, ReturnType.FullName: "System.Void", Parameters.Count: 1 } &&
          command.Parameters[0].ParameterType.FullName == "RoR2.ConCommandArgs" &&
          registration?.Fields.Any(f => f.Name == "commandName" && f.Argument.Value as string == name) == true &&
          registration.Fields.Any(f => f.Name == "flags" && Convert.ToInt32(f.Argument.Value) == 0),
          $"Local {name} console command");
    return command;
}
var buildCommand = plugin.GetType(commands)?.Methods.SingleOrDefault(m => m.Name == "SkipWithBuild");
foreach (var (method, name, scene) in new[]
{
    ("SkipToThreshold", "hp_threshold", "champrush"),
    ("SkipToHatchery", "hp_hatchery", "helminthroost"),
    ("SkipToSolus", "hp_solus", "solusweb")
})
{
    var command = LocalCommand(method, name);
    Check(InOrder(command, commands + "::SkipWithBuild") &&
          command?.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && i.Operand as string == scene) == true,
          $"{name} uses the shared test build for {scene}");
}
var stageTwoCommand = LocalCommand("SkipToStageTwo", "hp_stage2");
var bazaarCommand = LocalCommand("SkipToBazaar", "hp_bazaar");
Check(InOrder(bazaarCommand, commands + "::CanSkip", "HallowedPath.Plugin::get_HostTrial",
              "RoR2.SceneCatalog::GetSceneDefFromSceneName", "RoR2.Run::nextStageScene",
              "RoR2.SceneDef::AddDestinationsToWeightedSelection", "RoR2.Run::PickNextStageScene",
              "HallowedPath.TrialRoute::IsHallowedStage", "RoR2.Run::set_NetworkstageClearCount",
              "RoR2.Stage::BeginAdvanceStage") &&
      bazaarCommand?.Body.Instructions.Any(i => i.Operand as string == HallowedPath.TrialRoute.Bazaar) == true,
      "Bazaar test rolls and validates the ordinary exit before changing progress or travelling");
Check(bazaarCommand?.Body.Instructions.Single(i => i.Operand is MethodReference
          { Name: "set_NetworkstageClearCount" }).Previous.OpCode == OpCodes.Ldc_I4_1 &&
      bazaarCommand.Body.Instructions.All(i => i.Operand is not MethodReference
          { Name: "GiveStageThreeBuild" or "GiveBuild" or "PlaySound" or "PrepareBranchTest" }),
      "Leaving Stage 1 supplies the second clear without a build, forced branch or sound");
var stageThreeCommand = LocalCommand("SkipToStageThree", "hp_stage3");
Check(InOrder(stageThreeCommand, commands + "::CanSkip", "HallowedPath.Plugin::get_HostTrial",
              commands + "::PrepareBranch", "RoR2.Run::set_NetworkstageClearCount", "RoR2.Run::SetRunStopwatch",
              "RoR2.TeamManager::SetTeamLevel", commands + "::GiveStageThreeBuild", "RoR2.Stage::BeginAdvanceStage") &&
      InOrder(stageTwoCommand, commands + "::PrepareBranch", "RoR2.Stage::BeginAdvanceStage") &&
      InOrder(plugin.GetType(commands)?.Methods.Single(m => m.Name == "PrepareBranch"),
              "RoR2.Run::CanPickStage", "HallowedPath.Plugin::PrepareBranchTest"),
      "Stage 2 and Stage 3 commands validate branch before travel or gear changes");
Check(stageThreeCommand?.Body.Instructions.All(i => i.OpCode != OpCodes.Stfld) == true,
      "Direct Stage 3 test leaves the ordinary Stage 4 roll to the teleporter");
Check(InOrder(plugin.GetType(commands)?.Methods.SingleOrDefault(m => m.Name == "CanSkip"),
              "UnityEngine.Networking.NetworkServer::get_active", "HallowedPath.Plugin::get_BossExitsActive",
              "RoR2.SceneDef::stageOrder", "RoR2.Run::stageClearCount", "RoR2.TeleporterInteraction::get_isIdle",
              "RoR2.CharacterMaster::GetBody"), "Shared host, fresh run, idle teleporter and player readiness checks");
Check(InOrder(buildCommand, commands + "::CanSkip", "HallowedPath.Plugin::get_ShortcutsActive",
              "RoR2.Run::CanPickStage", "RoR2.Run::CanPickStage", "RoR2.Run::IsExpansionEnabled",
              "RoR2.Run::set_NetworkstageClearCount",
              "RoR2.Run::nextStageScene", "RoR2.Run::SetRunStopwatch", "RoR2.TeamManager::SetTeamLevel",
              commands + "::GiveBuild", "RoR2.Stage::BeginAdvanceStage"), "Validate both scenes and expansions before granting the boss test build and travelling");
Check(InOrder(Target("RoR2.TeleporterInteraction", "Start"), "RoR2.Run::PickNextStageSceneFromCurrentSceneDestinations") &&
      InOrder(stageTwoCommand, commands + "::CanSkip", "HallowedPath.Plugin::get_HostTrial", "RoR2.Run::nextStageScene",
              "RoR2.SceneDef::stageOrder", "RoR2.SceneDef::preventStageAdvanceCounter", "RoR2.Run::CanPickStage",
              "RoR2.Stage::BeginAdvanceStage"), "Stage 2 uses the teleporter's eligible destination");
Check(stageTwoCommand?.Body.Instructions.All(i => i.OpCode != OpCodes.Stfld &&
      i.Operand is not MethodReference { Name: "GiveBuild" or "PickNextStageScene" or "TrySpawnShrineCatastrophe" }) == true,
      "Stage 2 shortcut leaves destination, gear and shrine placement to the run");
Check(InOrder(Target("RoR2.Stage", "BeginAdvanceStage", "RoR2.SceneDef"), "RoR2.Stage::nextStage") &&
      InOrder(Target("RoR2.Stage", "Update"), "RoR2.Stage::nextStage", "RoR2.Run::AdvanceStage") &&
      InOrder(Target("RoR2.Run", "AdvanceStage", "RoR2.SceneDef"), "RoR2.Stage::CompleteServer",
              "RoR2.SceneDef::preventStageAdvanceCounter", "RoR2.Run::set_NetworkstageClearCount",
              "RoR2.Run::RecalculateDifficultyCoefficent"), "Stage travel counts the departure and updates difficulty");
var gameCalls = plugin.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
    .SelectMany(m => m.Body.Instructions.Where(i => i.Operand is MethodReference r && r.DeclaringType.Scope.Name == "RoR2")
        .Select(i => (Caller: m, Name: ((MethodReference)i.Operand).Name))).ToArray();
Check(!gameCalls.Any(c => c.Name is "CompleteReaperFight" or "AdvanceStage"),
      "Never repeat fight completion or bypass Stage travel");
Check(gameCalls.Where(c => c.Name == "BeginAdvanceStage").All(c => c.Caller == buildCommand || c.Caller == stageTwoCommand ||
    c.Caller == stageThreeCommand || c.Caller == bazaarCommand),
      "Only debug commands can skip stages");
Check(gameCalls.Where(c => c.Name == "set_NetworkstageClearCount")
               .All(c => c.Caller == buildCommand || c.Caller == stageThreeCommand || c.Caller == bazaarCommand),
      "Only debug skips past Stage 2 can set the clear count");
Check(gameCalls.Where(c => c.Name is "SetTeamLevel" or "SetRunStopwatch")
               .All(c => c.Caller == buildCommand || c.Caller == stageThreeCommand), "Only geared test commands can set level and time");
foreach (var member in plugin.GetMemberReferences().Where(m => m.DeclaringType.Scope.Name == "RoR2"))
{
    Check(member switch
    {
        MethodReference method => method.Resolve() is { IsPublic: true },
        FieldReference field => field.Resolve() is { IsPublic: true },
        _ => false
    }, "Public game member " + member.FullName);
}

Console.WriteLine($"{checks - failures}/{checks} assembly checks passed. Game module {game.Mvid}");
var previous = (checks, failures);
BossRouteTests.Run(Check);
TrialRouteTests.Run(Check);
int routeChecks = checks - previous.checks;
Console.WriteLine($"{routeChecks - (failures - previous.failures)}/{routeChecks} route checks passed.");
return failures == 0 ? 0 : 1;
