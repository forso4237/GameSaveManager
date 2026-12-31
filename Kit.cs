using System;
using System.Text.RegularExpressions;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using Il2CppAssets.Scripts.Data;
using Il2CppNinjaKiwi.Common.ResourceUtils;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Mod = GameSaveManager.GameSaveManager;

namespace GameSaveManager;

internal static class Kit
{
    public static readonly Color Cream = new Color32(255, 236, 196, 255);

    public const string Window = VanillaSprites.MainBgPanel;
    public const string Inset = VanillaSprites.BrownInsertPanel;
    public const string DarkInset = VanillaSprites.BrownInsertPanelDark;
    public const string SaveCard = VanillaSprites.MainBgPanel;
    public const string FolderCard = VanillaSprites.MainBGPanelBlue;
    public const string NewCard = VanillaSprites.GreenBtn;

    public static float Scale => 1.2f * Mathf.Min(1, Screen.width / (float) Screen.height / (16f / 9f));

    public static ModHelperPanel Box(ModHelperComponent parent, Info info, string sprite)
    {
        var box = parent.AddPanel(info, sprite);
        box.Background.raycastTarget = false;
        return box;
    }

    public static ModHelperText Text(ModHelperComponent parent, Info info, string text, float size,
        Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var label = parent.AddText(info, "", size, align);
        label.Text.AutoLocalize = false;
        label.Text.richText = false;
        label.SetText(text ?? "");
        label.Text.color = color ?? Color.white;
        label.Text.enableWordWrapping = false;
        label.Text.enableAutoSizing = true;
        label.Text.fontSizeMax = size;
        label.Text.fontSizeMin = size * 0.55f;
        label.Text.raycastTarget = false;
        return label;
    }

    public static ModHelperButton Button(ModHelperComponent parent, Info info, string sprite, string text, float size,
        Action onClick)
    {
        var button = parent.AddButton(info, sprite, Safe(onClick));
        Text(button, new Info("Label", 0, 8, info.Width * 0.84f, info.Height * 0.8f), text, size);
        return button;
    }

    public static ModHelperButton ChoiceButton(ModHelperComponent parent, Info info, string text, float size, bool selected,
        Action onClick) => Button(parent, info, ChoiceSprite(selected), text, size, onClick);

    public static void SetSelected(ModHelperButton button, bool selected) => button.Image.SetSprite(ChoiceSprite(selected));

    private static string ChoiceSprite(bool selected) => selected ? VanillaSprites.GreenBtnLong : VanillaSprites.BlueBtnLong;

    public static Action Safe(Action action) => () =>
    {
        try { action?.Invoke(); }
        catch (Exception e) { ModHelper.Error<Mod>(e); }
    };

    public static bool HasPicture(SpriteReference sprite) => sprite is not null && !string.IsNullOrEmpty(sprite.AssetGUID);

    public static void MapPicture(ModHelperComponent parent, Info info, string mapId)
    {
        var back = parent.AddImage(info, VanillaSprites.WhitePixel);
        back.Image.color = new Color32(90, 58, 26, 255);
        back.Image.raycastTarget = false;

        try
        {
            if (string.IsNullOrEmpty(mapId)) return;
            var details = GameData.Instance.mapSet.GetMapDetails(mapId);
            if (!HasPicture(details?.mapSprite)) return;

            var picture = back.AddImage(new Info("Picture", InfoPreset.FillParent), "");
            picture.Image.SetSprite(details.mapSprite);
            picture.Image.preserveAspect = false;
            picture.Image.raycastTarget = false;
        }
        catch (Exception e) { ModHelper.Warning<Mod>($"No picture for map {mapId}: {e.Message}"); }
    }

    public static ModHelperText CardFace(ModHelperComponent card, SavedGame save, string name, string note,
        float width, float height)
    {
        const float edge = 34, strip = 128;
        var picHeight = height - strip - edge;
        var picY = (strip - edge) / 2;
        MapPicture(card, new Info("Map", 0, picY, width - edge * 2, picHeight), save.Map);

        if (save.Round > 0)
        {
            Text(card, new Info("Round", -width / 2 + 200, picY - picHeight / 2 + 75, 320, 140),
                save.Round.ToString(), 130, align: TextAlignmentOptions.Left);
        }

        var mode = ModeName(save);
        if (mode != "")
        {
            var tagWidth = Mathf.Min(width * 0.6f, 70 + mode.Length * 30);
            var tag = Box(card, new Info("Mode", width / 2 - edge - 14 - tagWidth / 2, picY + picHeight / 2 - 54,
                tagWidth, 84), DarkInset);
            Text(tag, new Info("Text", InfoPreset.FillParent), mode, 46);
        }

        var noteWidth = note == "" ? 0 : 190;
        var label = Text(card, new Info("Name", -noteWidth / 2f, -height / 2 + strip / 2, width - 70 - noteWidth, 90), name,
            60, align: TextAlignmentOptions.Left);
        if (note != "")
        {
            Text(card, new Info("Age", width / 2 - 125, -height / 2 + strip / 2, 180, 80), note, 44, Cream,
                TextAlignmentOptions.Right);
        }
        return label;
    }

    public static string MapName(string mapId)
    {
        if (string.IsNullOrEmpty(mapId)) return "Unknown map";
        try
        {
            var name = mapId.Localize();
            if (!string.IsNullOrEmpty(name)) return name == mapId ? Spaced(mapId) : name;
        }
        catch { }
        return Spaced(mapId);
    }

    public static string ModeName(SavedGame save)
    {
        var mode = save.Mode ?? "";
        if (mode is "" or "Standard") return save.Difficulty ?? "";
        if (mode == "Clicks") return "CHIMPS";
        var dash = mode.LastIndexOf('-');
        return Spaced(dash >= 0 ? mode.Substring(dash + 1) : mode);
    }

    private static string Spaced(string s) => Regex.Replace(s, "(?<=[a-z])(?=[A-Z0-9])", " ");

    public static string Age(DateTime savedUtc)
    {
        if (savedUtc == default) return "";
        var span = DateTime.UtcNow - savedUtc;
        if (span.TotalMinutes < 1) return "now";
        if (span.TotalHours < 1) return $"{(int) span.TotalMinutes}m ago";
        if (span.TotalDays < 1) return $"{(int) span.TotalHours}h ago";
        return $"{(int) span.TotalDays}d ago";
    }
}
