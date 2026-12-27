using Mono.Cecil;
using Mono.Cecil.Cil;

// Inspect the real IL without loading Unity or starting a game.
if (args.Length != 2)
{
    Console.Error.WriteLine("Expected the game's Managed directory and the compiled plugin path. See README.md.");
    return 2;
}

using var game = ModuleDefinition.ReadModule(Path.Combine(args[0], "RoR2.dll"));
using var plugin = ModuleDefinition.ReadModule(args[1]);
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
Target("RoR2.Run", "AdvanceStage", "RoR2.SceneDef");
Target("RoR2.ChampRushMissionController", "CompleteReaperFight");
Target("RoR2.ChampRushOrbController", "OpenPortal", "System.Boolean");
Target("EntityStates.ChampRush.ChampRushDoorState", "EnableDoor");
Target("EntityStates.Missions.ProvidenceBossEncounter.EncounterFinished", "OnEnter");

Console.WriteLine($"{checks - failures}/{checks} assembly checks passed. Game module {game.Mvid}");
return failures == 0 ? 0 : 1;
