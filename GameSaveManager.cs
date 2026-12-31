global using BTD_Mod_Helper.Extensions;
using System;
using MelonLoader;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.ModOptions;
using Il2CppAssets.Scripts.Unity.UI_New.Pause;
using UnityEngine;
using GameSaveManager;

[assembly: MelonInfo(typeof(GameSaveManager.GameSaveManager), ModHelperData.Name, ModHelperData.Version, ModHelperData.RepoOwner)]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]

namespace GameSaveManager;

public class GameSaveManager : BloonsTD6Mod
{
    public static readonly ModSettingHotkey SaveHotkey = new(KeyCode.F6)
    {
        description = "Save the game you're in."
    };

    public static readonly ModSettingHotkey LoadHotkey = new(KeyCode.F7)
    {
        description = "Load your newest save."
    };

    public static readonly ModSettingHotkey MenuHotkey = new(KeyCode.F8)
    {
        description = "Open Saved Games, from the main menu or while paused."
    };

    public static readonly ModSettingBool MainMenuButton = new(true)
    {
        description = "Show the Play From Save button above Play on the main menu."
    };

    public static readonly ModSettingBool PauseMenuButton = new(true)
    {
        description = "Show a Saves button in the pause menu."
    };

    public static readonly ModSettingEnum<SaveSort> SortBy = new(SaveSort.Newest)
    {
        description = "The order of your saves. The button in Saved Games changes this too."
    };

    public static readonly ModSettingString CurrentFolder = new(SaveStore.DefaultFolder)
    {
        description = "The folder new saves go into. It follows the last folder you opened."
    };

    public static readonly ModSettingButton CatalogButton = new(new Action(SavesMenu.OpenMenu))
    {
        displayName = "Saved Games",
        buttonText = "Open"
    };

    public override void OnApplicationStart()
    {
        ModHelper.Msg<GameSaveManager>("Game Save Manager loaded! F6 = save, F7 = load newest, F8 = open Saved Games.");
    }

    public override void OnUpdate()
    {
        SaveLoadUI.UpdateMainMenu();

        if (SaveHotkey.JustPressed()) GameStateManager.Save();
        if (LoadHotkey.JustPressed()) GameStateManager.QuickLoad();
        if (MenuHotkey.JustPressed()) SavesMenu.OpenMenu();
    }

    public override void OnMainMenu() => SaveLoadUI.OnMainMenu();
    public override void OnMatchStart() => Launcher.OnMatchStart();
    public override void OnPauseScreenOpened(PauseScreen pauseScreen) => SaveLoadUI.OnPause(pauseScreen);
}
