using System;
using BTD_Mod_Helper;
using HarmonyLib;
using Il2CppAssets.Scripts.Unity.Menu;
using Mod = GameSaveManager.GameSaveManager;

namespace GameSaveManager.Patches;

[HarmonyPatch(typeof(MenuManager), nameof(MenuManager.ProcessEscape))]
internal static class MenuManager_ProcessEscape
{
    [HarmonyPrefix]
    private static bool Prefix()
    {
        try { return !SavesMenu.HandleEscape(); }
        catch (Exception e)
        {
            ModHelper.Warning<Mod>(e);
            return true;
        }
    }
}
