using HarmonyLib;
using Verse;

namespace ArtificialBloodBag;

/// <summary>
/// Entry point. RimWorld creates one instance of every <see cref="Mod"/> subclass
/// while loading mods, before any defs are loaded.
/// Code that needs defs belongs in a static constructor of a class marked
/// [StaticConstructorOnStartup] instead; those run once the game has finished loading.
/// </summary>
public class ModEntry : Mod
{
    public ModEntry(ModContentPack content) : base(content)
    {
        // Applies every [HarmonyPatch] class in this assembly (see Patches/).
        new Harmony(content.PackageIdPlayerFacing).PatchAll(typeof(ModEntry).Assembly);
        Log.Message($"[{content.Name}] Loaded.");
    }
}