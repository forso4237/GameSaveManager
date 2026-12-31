using System;
using System.Collections;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.UI.BTD6;
using Il2Cpp;
using Il2CppAssets.Scripts.Unity.UI_New.Main;
using Il2CppAssets.Scripts.Unity.UI_New.Pause;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Mod = GameSaveManager.GameSaveManager;

namespace GameSaveManager;

public static class SaveLoadUI
{
    private const string ButtonName = "GameSaveManagerBtn";

    private const string MainMenuLabel = "Play From Save";
    private const float MainMenuScale = 0.7f;

    private static MainMenu _menu;
    private static GameObject _button;
    private static RectTransform _picture;
    private static NK_TextMeshProUGUI _label;

    public static void OnMainMenu()
    {
        _button = null;
        _menu = null;
        try
        {
            if (!Mod.MainMenuButton) return;
            _menu = MainMenuUI.GetCanvas()?.GetComponentInChildren<MainMenu>();
            var mods = _menu == null ? null : _menu.transform.Find("BottomButtonGroup/Mods");
            if (mods == null) return;

            var old = mods.parent.Find(ButtonName);
            _button = old != null ? old.gameObject : CopyModsButton(mods.gameObject);
            _picture = _button.GetComponentInChildren<Button>(true).transform.Cast<RectTransform>();
            _label = _button.GetComponentInChildren<NK_TextMeshProUGUI>();
        }
        catch (Exception e)
        {
            ModHelper.Warning<Mod>(e);
            _button = null;
        }
    }

    private static GameObject CopyModsButton(GameObject mods)
    {
        var button = mods.Duplicate(mods.transform.parent);
        button.name = ButtonName;
        button.transform.localScale = mods.transform.localScale * MainMenuScale;

        foreach (var match in button.GetComponentsInChildren<MatchLocalPosition>(true)) UnityEngine.Object.Destroy(match);

        foreach (var child in button.GetComponentsInChildren<Transform>(true))
            if (child.name.StartsWith("ParagonAvailable")) child.gameObject.SetActive(false);

        button.GetComponentInChildrenByName<Image>("Button").SetSprite(ModContent.GetSprite<Mod>("PlayFromSaveBtn"));
        button.GetComponentInChildren<Button>(true).SetOnClick(SavesMenu.OpenMenu);

        var label = button.GetComponentInChildren<NK_TextMeshProUGUI>();
        label.AutoLocalize = false;
        label.localizeKey = MainMenuLabel;
        label.SetText(MainMenuLabel);
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;
        return button;
    }

    public static void UpdateMainMenu()
    {
        if (_button == null || _menu == null || _picture == null) return;

        var play = _menu.playBtn;
        var show = Mod.MainMenuButton && play != null && play.gameObject.activeInHierarchy;
        if (_button.activeSelf != show) _button.SetActive(show);
        if (!show) return;

        if (_label != null && _label.text != MainMenuLabel) _label.SetText(MainMenuLabel);

        var playBox = WorldBox(play.transform.Cast<RectTransform>());
        var picture = WorldBox(_picture);
        var bottom = picture.yMin;
        if (_label != null) bottom = Mathf.Min(bottom, WorldBox(_label.rectTransform).yMin);

        var move = new Vector3(playBox.center.x - picture.center.x, playBox.yMax + playBox.height * 0.06f - bottom, 0);
        if (move.sqrMagnitude > 0.0001f) _button.transform.position += move;
    }

    private static Rect WorldBox(RectTransform t)
    {
        Vector2 a = t.TransformPoint(t.rect.min), b = t.TransformPoint(t.rect.max);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    private static Sprite Icon => ModContent.GetSprite<Mod>("SaveIcon");

    public static void OnPause(PauseScreen pauseScreen)
    {
        if (Mod.PauseMenuButton) MelonCoroutines.Start(AddButton(pauseScreen));
    }

    private static IEnumerator AddButton(PauseScreen pauseScreen)
    {
        yield return null;

        try
        {
            if (pauseScreen == null) yield break;
            var group = pauseScreen.sidePanel.transform.GetChild(0).gameObject;
            if (group.transform.Find(ButtonName) != null) yield break;

            var hotkeys = group.GetComponentInChildrenByName<RectTransform>("Hotkeys");
            if (hotkeys == null) yield break;

            var copy = hotkeys.gameObject.Duplicate(group.transform);
            copy.name = ButtonName;
            copy.GetComponent<Button>().SetOnClick(SavesMenu.OpenMenu);
            var picture = copy.GetComponentInChildrenByName<Image>("Image");
            picture.SetSprite(Icon);
            picture.transform.Cast<RectTransform>().sizeDelta = new Vector2(170, 170);

            var label = copy.GetComponentInChildren<NK_TextMeshProUGUI>();
            label.AutoLocalize = false;
            label.SetText("Saves");
        }
        catch (Exception e) { ModHelper.Warning<Mod>(e); }
    }
}
