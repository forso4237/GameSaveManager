using System;
using System.Collections;
using BTD_Mod_Helper;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using MelonLoader;
using UnityEngine;
using Mod = GameSaveManager.GameSaveManager;

namespace GameSaveManager;

public static class Launcher
{
    private const string MainMenuScene = "MainMenuUi";

    private static SavedGame _pending;

    public static void Play(SavedGame save)
    {
        if (save == null) return;

        if (InGame.instance != null)
        {
            var here = InGameData.CurrentGame?.selectedMap;
            if (string.IsNullOrEmpty(save.Map) || save.Map == here)
            {
                SavesMenu.CloseMenu();
                GameStateManager.LoadGame(save);
                return;
            }

            SaveDialogs.Confirm("Leave this game?",
                $"This save is on {Kit.MapName(save.Map)}. You're on {Kit.MapName(here)}.", "Leave",
                () => StartMatch(save));
            return;
        }

        if (HasUnfinishedGame(save.Map))
        {
            SaveDialogs.Confirm("Replace your unfinished game?",
                $"BTD6 has an unfinished game of yours on {Kit.MapName(save.Map)}. Playing this save replaces it.",
                "Replace", () => StartMatch(save));
            return;
        }

        StartMatch(save);
    }

    private static bool HasUnfinishedGame(string map)
    {
        try { return !string.IsNullOrEmpty(map) && Game.Player.Data.HasSavedMap(map); }
        catch (Exception e)
        {
            ModHelper.Warning<Mod>(e);
            return false;
        }
    }

    private static void StartMatch(SavedGame save)
    {
        if (string.IsNullOrEmpty(save.Map))
        {
            GameStateManager.Notify("This save doesn't know its map. Start a game on that map, then load it from there.");
            return;
        }
        MelonCoroutines.Start(StartMatchRoutine(save));
    }

    private static IEnumerator StartMatchRoutine(SavedGame save)
    {
        yield return null;

        if (InGame.instance != null)
        {
            InGame.instance.QuitToMainMenu();

            var waited = 0f;
            while (!OnMainMenu())
            {
                waited += Time.unscaledDeltaTime;
                if (waited > 60)
                {
                    GameStateManager.Notify("Couldn't get back to the main menu, so the save wasn't loaded.");
                    yield break;
                }
                yield return null;
            }
            yield return null;
        }

        try
        {
            InGameData.CreateNewInstance();
            var game = InGameData.Editable;
            game.selectedMap = save.Map;
            game.selectedDifficulty = string.IsNullOrEmpty(save.Difficulty) ? "Easy" : save.Difficulty;
            game.selectedMode = string.IsNullOrEmpty(save.Mode) ? "Standard" : save.Mode;

            var details = GameData.Instance.mapSet.GetMapDetails(save.Map);
            if (details == null)
            {
                GameStateManager.Notify("BTD6 doesn't have that map, so the save can't be started.");
                yield break;
            }
            game.selectedMapDifficulty = details.difficulty;

            _pending = save;
            UI.instance.LoadGame();
        }
        catch (Exception e)
        {
            _pending = null;
            ModHelper.Error<Mod>(e);
            GameStateManager.Notify("Couldn't start that map. See the MelonLoader console.");
        }
    }

    private static bool OnMainMenu() =>
        InGame.instance == null && MenuManager.instance != null && !MenuManager.instance.IsTransitioning &&
        MenuManager.instance.IsCurrentMenu(MainMenuScene);

    public static void OnMatchStart()
    {
        if (_pending == null) return;
        var save = _pending;
        _pending = null;
        if (InGameData.CurrentGame?.selectedMap == save.Map) MelonCoroutines.Start(LoadWhenReady(save));
    }

    private static IEnumerator LoadWhenReady(SavedGame save)
    {
        for (var i = 0; i < 60; i++) yield return null;
        if (InGame.instance != null) GameStateManager.LoadGame(save);
    }
}
