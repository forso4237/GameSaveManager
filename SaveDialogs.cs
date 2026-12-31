using System;
using System.Collections.Generic;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppTMPro;
using UnityEngine;
using Mod = GameSaveManager.GameSaveManager;

namespace GameSaveManager;

internal static class Clipboard
{
    public static bool Set(string text)
    {
        try { GUIUtility.systemCopyBuffer = text ?? ""; return true; }
        catch (Exception e) { ModHelper.Warning<Mod>(e); return false; }
    }

    public static string Get()
    {
        try { return GUIUtility.systemCopyBuffer ?? ""; }
        catch (Exception e) { ModHelper.Warning<Mod>(e); return ""; }
    }
}

public static class SaveDialogs
{
    private const string RootName = "GSM_Dialog";

    private static ModHelperPanel Window(string title, float width, float height)
    {
        Close();
        var sheet = CommonForegroundScreen.instance.transform.gameObject.AddModHelperPanel(
            new Info(RootName, InfoPreset.FillParent), VanillaSprites.WhitePixel);
        sheet.Background.color = new Color(0, 0, 0, 0.72f);
        sheet.transform.SetAsLastSibling();

        var window = sheet.AddPanel(new Info("Window", 0, 0, width, height), Kit.Window);
        Kit.Text(window, new Info("Title", 0, height / 2 - 110, width - 340, 120), title, 100);
        window.transform.localScale = Vector3.one * Kit.Scale;
        window.AddButton(new Info("Close", width / 2 - 20, height / 2 - 20, 170), VanillaSprites.CloseBtn, Kit.Safe(Close));
        return window;
    }

    public static bool IsOpen => CommonForegroundScreen.instance != null &&
                                 CommonForegroundScreen.instance.transform.Find(RootName) != null;

    public static void Close()
    {
        try
        {
            if (CommonForegroundScreen.instance == null) return;
            var old = CommonForegroundScreen.instance.transform.Find(RootName);
            if (old == null) return;
            old.gameObject.name = RootName + "_old";
            old.gameObject.SetActive(false);
            old.gameObject.Destroy();
        }
        catch (Exception e) { ModHelper.Warning<Mod>(e); }
    }

    private static ModHelperInputField Input(ModHelperComponent parent, Info info, string value, int maxLength,
        Action<string> onChange = null)
    {
        var field = parent.AddInputField(info, value, Kit.DarkInset, onChange, 72,
            TMP_InputField.CharacterValidation.None, TextAlignmentOptions.Left, "", 45);
        field.InputField.characterLimit = maxLength;
        return field;
    }

    private static string Read(ModHelperInputField field) => (field?.InputField?.text ?? "").Trim();

    public static void OpenSave(SavedGame pending, Action onSaved = null)
    {
        if (CommonForegroundScreen.instance == null) return;
        const float width = 2300, height = 1240, cardWidth = 860, cardHeight = 760;

        var window = Window("Save This Game", width, height);
        var name = GameStateManager.DefaultSaveName(pending);
        var folder = StartFolder();

        var card = Kit.Box(window, new Info("Card", -width / 2 + 100 + cardWidth / 2, -60, cardWidth, cardHeight), Kit.SaveCard);
        var cardName = Kit.CardFace(card, pending, name, "", cardWidth, cardHeight);

        const float right = 480, rightWidth = 1180;
        var field = Input(window, new Info("Name", right, 235, rightWidth, 150), name, 40, text => cardName.SetText(text));

        var folders = window.AddScrollPanel(new Info("Folders", right, -45, rightWidth, 340), RectTransform.Axis.Vertical,
            Kit.Inset, 14, 20);
        var buttons = new List<(string Path, ModHelperButton Button)>();
        foreach (var path in SaveStore.ListFolders())
        {
            if (SaveStore.IsLegacy(path)) continue;
            var row = ModHelperPanel.Create(new Info("Row", rightWidth - 60, 110));
            var thisPath = path;
            var button = Kit.ChoiceButton(row, new Info("Folder", 0, 0, rightWidth - 60, 110), path.Replace("/", "  /  "), 56,
                path == folder, () =>
                {
                    folder = thisPath;
                    foreach (var (p, b) in buttons)
                        Kit.SetSelected(b, p == folder);
                });
            buttons.Add((path, button));
            folders.AddScrollContent(row);
        }

        Kit.Button(window, new Info("Save", right, -400, 900, 270), VanillaSprites.GreenBtnLong, "Save", 130, () =>
        {
            var typed = Read(field);
            if (typed == "") typed = GameStateManager.DefaultSaveName(pending);

            if (SaveStore.Exists(folder, typed))
            {
                Confirm("Replace that save?", $"There's already a save called \"{typed}\" in {folder}.", "Replace",
                    () => Commit(typed));
                return;
            }
            Close();
            Commit(typed);
        });

        void Commit(string typed)
        {
            Mod.CurrentFolder.SetValueAndSave(folder);
            GameStateManager.CommitSave(pending, folder, typed);
            onSaved?.Invoke();
        }
    }

    private static string StartFolder()
    {
        string current = Mod.CurrentFolder;
        var folders = SaveStore.ListFolders();
        return folders.Contains(current) && !SaveStore.IsLegacy(current) ? current : SaveStore.DefaultFolder;
    }

    public static void Confirm(string title, string message, string yes, Action onYes)
    {
        if (CommonForegroundScreen.instance == null) return;
        var window = Window(title, 1700, 820);
        var text = Kit.Text(window, new Info("Message", 0, 40, 1480, 300), message, 66);
        text.Text.enableWordWrapping = true;

        Kit.Button(window, new Info("No", -390, -255, 640, 210), VanillaSprites.BlueBtnLong, "Cancel", 80, Close);
        Kit.Button(window, new Info("Yes", 390, -255, 640, 210), VanillaSprites.RedBtnLong, yes, 80, () =>
        {
            Close();
            onYes?.Invoke();
        });
    }

    public static void AskName(string title, string value, string ok, Action<string> onOk)
    {
        if (CommonForegroundScreen.instance == null) return;
        var window = Window(title, 1700, 760);
        var field = Input(window, new Info("Name", 0, 40, 1400, 160), value, 40);
        Kit.Button(window, new Info("Ok", 0, -220, 700, 220), VanillaSprites.GreenBtnLong, ok, 90, () =>
        {
            var typed = Read(field);
            if (typed == "") return;
            Close();
            onOk(typed);
        });
    }

    public static void PickFolder(string title, Action<string> onPick)
    {
        if (CommonForegroundScreen.instance == null) return;
        var window = Window(title, 1500, 1300);
        var list = window.AddScrollPanel(new Info("Folders", 0, -80, 1320, 960), RectTransform.Axis.Vertical,
            Kit.Inset, 18, 28);
        foreach (var path in SaveStore.ListFolders())
        {
            if (SaveStore.IsLegacy(path)) continue;
            var thisPath = path;
            var row = ModHelperPanel.Create(new Info("Row", 1240, 140));
            Kit.ChoiceButton(row, new Info("Folder", 0, 0, 1240, 140), path.Replace("/", "  /  "), 66, false, () =>
            {
                Close();
                onPick(thisPath);
            });
            list.AddScrollContent(row);
        }
    }

    public static void Share(SaveRef save)
    {
        if (CommonForegroundScreen.instance == null) return;
        var window = Window("Share This Save", 1700, 900);
        var result = Kit.Text(window, new Info("Result", 0, -310, 1500, 180),
            "A code is one line of text. Send it to anyone.", 54);
        result.Text.enableWordWrapping = true;

        Kit.Button(window, new Info("Code", 0, 150, 900, 220), VanillaSprites.GreenBtnLong, "Copy Code", 90, () =>
        {
            var code = SaveCodec.Encode(save.Data);
            result.SetText(code != null && Clipboard.Set(code) ? "Copied! Paste it anywhere." : "Couldn't copy the code.");
        });
        Kit.Button(window, new Info("File", 0, -90, 900, 220), VanillaSprites.BlueBtnLong, "Save As File", 90, () =>
        {
            var path = SaveStore.ExportToFile(save);
            result.SetText(path != null ? $"Saved to {path}" : "Couldn't save the file.");
        });
    }

    public static void Import(string folder, Action onDone)
    {
        if (CommonForegroundScreen.instance == null) return;
        var window = Window("Import Saves", 1700, 900);
        var result = Kit.Text(window, new Info("Result", 0, -310, 1500, 180),
            $"Copy a code first, then press Paste Code. It goes into {folder}.", 54);
        result.Text.enableWordWrapping = true;

        Kit.Button(window, new Info("Code", 0, 150, 900, 220), VanillaSprites.GreenBtnLong, "Paste Code", 90, () =>
        {
            if (GameStateManager.ImportCode(Clipboard.Get(), folder))
            {
                Close();
                onDone?.Invoke();
            }
            else result.SetText("That isn't a save code. Make sure you copied the whole thing.");
        });
        Kit.Button(window, new Info("File", 0, -90, 900, 220), VanillaSprites.BlueBtnLong, "Import Files", 90, () =>
        {
            var count = SaveStore.ImportFromFolder(folder);
            if (count > 0)
            {
                Close();
                onDone?.Invoke();
            }
            else result.SetText($"Put save files in {SaveStore.ImportsPath}, then press this again.");
        });
    }
}
