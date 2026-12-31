using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.Settings;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using Mod = GameSaveManager.GameSaveManager;
using Object = Il2CppSystem.Object;

namespace GameSaveManager;

public enum SaveSort
{
    Newest,
    Round,
    Map
}

public class SavesMenu : ModGameMenu<HotkeysScreen>
{
    private const float Width = 3500, Height = 1800, MenuY = -95;
    private const int CardsPerRow = 4;
    private const float CardWidth = 790, CardHeight = 625, CardGap = 36;

    private ModHelperPanel _root;
    private ModHelperPanel _page;
    private ModHelperScrollPanel _grid;
    private string _folder = SaveStore.DefaultFolder;
    private string _search = "";

    public static void OpenMenu()
    {
        var menus = MenuManager.instance;
        if (menus == null || GetInstance<SavesMenu>().IsOpen && menus.MenuInStack(SceneNames.HotkeysUI)) return;

        if (InGame.instance != null && !menus.MenuInStack(SceneNames.PauseScreenUI))
        {
            GameStateManager.Notify("Pause the game first, then open your saves.");
            return;
        }
        MelonCoroutines.Start(OpenRoutine());
    }

    private static IEnumerator OpenRoutine()
    {
        var menus = MenuManager.instance;
        if (menus.MenuInStack(SceneNames.HotkeysUI))
        {
            menus.CloseCurrentMenu();
            for (var i = 0; i < 180 && (menus.IsTransitioning || menus.MenuInStack(SceneNames.HotkeysUI)); i++)
                yield return null;
            if (menus.MenuInStack(SceneNames.HotkeysUI)) yield break;
        }
        Open<SavesMenu>();
    }

    public static void CloseMenu()
    {
        if (MenuManager.instance != null && GetInstance<SavesMenu>().IsOpen) MenuManager.instance.CloseCurrentMenu();
    }

    public static bool HandleEscape()
    {
        if (SaveDialogs.IsOpen)
        {
            SaveDialogs.Close();
            return true;
        }

        var menu = GetInstance<SavesMenu>();
        if (!menu.IsOpen || menu.Closing || menu._page == null) return false;

        if (menu._grid == null) menu.ShowGrid();
        else if (menu._search != "")
        {
            menu._search = "";
            menu.ShowGrid();
        }
        else if (!IsSection(menu._folder)) menu.GoTo(ParentOf(menu._folder));
        else return false;

        MenuManager.instance.buttonClick3Sound?.Play("ClickSounds");
        return true;
    }

    public override bool OnMenuOpened(Object data)
    {
        GameMenu.gameObject.DestroyAllChildren();
        GameMenu.saved = true;

        var header = CommonForegroundHeader;
        if (header != null) header.SetText("Saved Games");

        _root = GameMenu.gameObject.AddModHelperPanel(new Info("SavesRoot", InfoPreset.FillParent));
        _page = null;
        _search = "";
        _folder = Mod.CurrentFolder;
        if (!SaveStore.ListFolders().Contains(_folder)) _folder = SaveStore.DefaultFolder;

        ShowGrid();
        return true;
    }

    public override void OnMenuClosed()
    {
        StopDrag();
        SaveDialogs.Close();
    }

    private ModHelperPanel NewPage(string name)
    {
        StopDrag();
        _dropTargets.Clear();
        _keepAlive.Clear();
        if (_page != null)
        {
            _page.gameObject.SetActive(false);
            _page.gameObject.Destroy();
        }
        _page = _root.AddPanel(new Info(name, 0, MenuY * Kit.Scale, Width, Height), Kit.Window);
        _page.transform.localScale = Vector3.one * Kit.Scale;
        return _page;
    }

    private static string TopFolder(string path) => path.Split('/')[0];
    private static string LeafName(string path) => path.Substring(path.LastIndexOf('/') + 1);
    private static string ParentOf(string path) => path.Contains('/') ? path.Substring(0, path.LastIndexOf('/')) : "";

    private void GoTo(string folder)
    {
        _folder = folder;
        if (!SaveStore.IsLegacy(folder)) Mod.CurrentFolder.SetValueAndSave(folder);
        ShowGrid();
    }

    private void ShowGrid()
    {
        var page = NewPage("Grid");
        const float top = Height / 2;

        var tabs = page.AddScrollPanel(new Info("Tabs", -720, top - 120, 1880, 140), RectTransform.Axis.Horizontal, null, 14);
        var strip = tabs.ScrollContent.RectTransform;
        strip.anchorMin = new Vector2(0, 0);
        strip.anchorMax = new Vector2(0, 1);
        strip.pivot = new Vector2(0, 0.5f);
        strip.anchoredPosition = Vector2.zero;
        foreach (var folder in SaveStore.ListChildFolders(""))
        {
            var path = folder;
            var tab = Kit.ChoiceButton(tabs.ScrollContent, new Info("Tab", Mathf.Clamp(150 + folder.Length * 36, 330, 720), 130),
                folder, 64, TopFolder(_folder) == folder, () => GoTo(path));
            if (!SaveStore.IsLegacy(folder)) _dropTargets.Add((tab.RectTransform, folder));
        }
        tabs.ScrollContent.AddButton(new Info("NewSection", 120), VanillaSprites.AddMoreBtn,
            Kit.Safe(() => NewFolder("")));

        var search = page.AddInputField(new Info("Search", 570, top - 120, 620, 120), _search, Kit.DarkInset,
            new Action<string>(text =>
            {
                _search = (text ?? "").Trim();
                FillGrid();
            }), 60, TMP_InputField.CharacterValidation.None, TextAlignmentOptions.Left, "Search", 40);
        search.InputField.characterLimit = 30;

        SaveSort sort = Mod.SortBy;
        Kit.Button(page, new Info("Sort", 1075, top - 120, 350, 130), VanillaSprites.BlueBtnLong, sort.ToString(), 60, () =>
        {
            Mod.SortBy.SetValueAndSave((SaveSort) (((int) sort + 1) % 3));
            ShowGrid();
        });
        Kit.Button(page, new Info("Import", 1470, top - 120, 390, 145), VanillaSprites.YellowBtnLong, "Import", 66,
            () => SaveDialogs.Import(SaveStore.IsLegacy(_folder) ? SaveStore.DefaultFolder : _folder, ShowGrid));

        var sheet = Kit.Box(page, new Info("Sheet", 0, -90, Width - 100, Height - 300), Kit.Inset);
        var barY = (Height - 300) / 2 - 80;
        var nested = _folder.Contains('/');
        if (nested)
        {
            var up = sheet.AddButton(new Info("Up", -Width / 2 + 160, barY, 120), VanillaSprites.BackBtn,
                Kit.Safe(() => GoTo(ParentOf(_folder))));
            _dropTargets.Add((up.RectTransform, ParentOf(_folder)));
        }
        Kit.Text(sheet, new Info("Path", nested ? -560 : -640, barY, 1900, 100), nested ? _folder.Replace("/", "  /  ") : CountText(_folder), 70,
            align: TextAlignmentOptions.Left);

        if (!SaveStore.IsLegacy(_folder))
        {
            Kit.Button(sheet, new Info("AddInside", _folder == SaveStore.DefaultFolder ? 1405 : 1060, barY, 480, 125), VanillaSprites.BlueBtnLong, "New Folder", 56,
                () => NewFolder(_folder));
            if (_folder != SaveStore.DefaultFolder)
            {
                Kit.Button(sheet, new Info("DeleteFolder", 1480, barY, 330, 125), VanillaSprites.RedBtnLong, "Delete", 56,
                    DeleteFolder);
            }
        }

        _grid = sheet.AddScrollPanel(new Info("Cards", 0, -70, Width - 140, Height - 460), RectTransform.Axis.Vertical, null,
            CardGap, 20);
        FillGrid();
    }

    private void FillGrid()
    {
        if (_grid == null) return;
        _grid.ScrollContent.gameObject.DestroyAllChildren();
        _dropTargets.RemoveAll(t => t.IsCard);

        var cards = new List<ModHelperComponent>();
        var searching = _search != "";
        if (!searching) cards.AddRange(SaveStore.ListChildFolders(_folder).Select(FolderCard));

        var saves = searching
            ? SaveStore.ListFolders().SelectMany(SaveStore.ListSaves).Where(Matches)
            : SaveStore.ListSaves(_folder);
        cards.AddRange(Sorted(saves).Select(SaveCard));

        if (InGame.instance != null && !searching && !SaveStore.IsLegacy(_folder)) cards.Add(NewSaveCard());

        if (cards.Count == 0)
        {
            var empty = ModHelperPanel.Create(new Info("Empty", Width - 220, 500));
            Kit.Text(empty, new Info("Text", InfoPreset.FillParent),
                searching ? "No saves match that." : "Nothing here yet. Press F6 in a game to save it.", 80);
            _grid.AddScrollContent(empty);
            return;
        }

        for (var i = 0; i < cards.Count; i += CardsPerRow)
        {
            var row = ModHelperPanel.Create(
                new Info("Row", CardsPerRow * CardWidth + (CardsPerRow - 1) * CardGap, CardHeight), null,
                RectTransform.Axis.Horizontal, CardGap);
            foreach (var card in cards.Skip(i).Take(CardsPerRow)) row.Add(card);
            _grid.AddScrollContent(row);
        }
        _grid.ScrollRect.verticalNormalizedPosition = 1;
    }

    private bool Matches(SaveRef save) =>
        $"{save.DisplayName} {Kit.MapName(save.Data.Map)} {Kit.ModeName(save.Data)} {save.Data.Round}"
            .Contains(_search, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<SaveRef> Sorted(IEnumerable<SaveRef> saves) => (SaveSort) Mod.SortBy switch
    {
        SaveSort.Round => saves.OrderByDescending(s => s.Data.Round),
        SaveSort.Map => saves.OrderBy(s => Kit.MapName(s.Data.Map)).ThenByDescending(s => s.Data.Round),
        _ => saves.OrderByDescending(s => s.Data.SavedAtUtc)
    };

    private static ModHelperButton BlankCard(string name, string sprite, Action onClick)
    {
        return ModHelperButton.Create(new Info(name, CardWidth, CardHeight), sprite, Kit.Safe(onClick));
    }

    private ModHelperComponent NewSaveCard()
    {
        var card = BlankCard("NewSave", Kit.NewCard,
            () => GameStateManager.Save(() => GoTo(Mod.CurrentFolder)));

        Kit.Text(card, new Info("Plus", 0, 70, 460, 400), "+", 360);
        Kit.Text(card, new Info("Label", 0, -CardHeight / 2 + 130, CardWidth - 80, 120), "Save This Match", 82);
        return card;
    }

    private ModHelperComponent SaveCard(SaveRef save)
    {
        var card = BlankCard("Save", Kit.SaveCard, () =>
        {
            if (_ghost == null) ShowSave(save);
        });
        Kit.CardFace(card, save.Data, save.DisplayName, Kit.Age(save.Data.SavedAtUtc), CardWidth, CardHeight);
        MakeDraggable(card, save.DisplayName, dest => SaveStore.MoveSave(save, dest) != null);
        return card;
    }

    private ModHelperComponent FolderCard(string path)
    {
        var card = BlankCard("Folder", Kit.FolderCard, () =>
        {
            if (_ghost == null) GoTo(path);
        });

        var saves = SavesInside(path);
        var maps = saves.Select(s => s.Data.Map).Where(m => !string.IsNullOrEmpty(m)).Distinct().Take(4).ToList();

        const float areaW = CardWidth - 68, areaH = CardHeight - 160, gap = 20;
        var columns = maps.Count > 1 ? 2 : 1;
        var rows = maps.Count > 2 ? 2 : 1;
        var picW = (areaW - gap * (columns - 1)) / columns;
        var picH = (areaH - gap * (rows - 1)) / rows;
        for (var i = 0; i < maps.Count; i++)
        {
            var x = (i % columns - (columns - 1) / 2f) * (picW + gap);
            var y = 47 + ((rows - 1) / 2f - i / columns) * (picH + gap);
            Kit.MapPicture(card, new Info("Map" + i, x, y, picW, picH), maps[i]);
        }

        Kit.Text(card, new Info("Name", -150, -CardHeight / 2 + 65, CardWidth - 340, 100), LeafName(path), 64,
            align: TextAlignmentOptions.Left);
        Kit.Text(card, new Info("Count", CardWidth / 2 - 165, -CardHeight / 2 + 65, 270, 80), saves.Count == 1 ? "1 save" : $"{saves.Count} saves", 52, Kit.Cream,
            TextAlignmentOptions.Right);

        if (!SaveStore.IsLegacy(path))
        {
            MakeDraggable(card, LeafName(path), dest => SaveStore.MoveFolder(path, dest));
            _dropTargets.Add(new DropTarget(card.RectTransform, path, true));
        }
        return card;
    }

    private static List<SaveRef> SavesInside(string path) => SaveStore.ListFolders()
        .Where(f => f == path || f.StartsWith(path + "/")).SelectMany(SaveStore.ListSaves).ToList();

    private static string CountText(string path)
    {
        var folders = SaveStore.ListChildFolders(path).Count;
        var saves = SavesInside(path).Count;
        var text = saves == 1 ? "1 save" : $"{saves} saves";
        return folders == 0 ? text : text + (folders == 1 ? ", 1 folder" : $", {folders} folders");
    }

    private static bool IsSection(string path) => !path.Contains('/');

    private void NewFolder(string parent)
    {
        var kind = parent == "" ? "Section" : "Folder";
        SaveDialogs.AskName(parent == "" ? "New Section" : $"New Folder in {LeafName(parent)}", "", $"Make {kind}", name =>
        {
            var path = SaveStore.CombineFolder(parent, name);
            if (SaveStore.CreateFolder(path)) GoTo(path);
            else GameStateManager.Notify($"That {kind.ToLower()} name can't be used.");
        });
    }

    private void DeleteFolder()
    {
        var path = _folder;
        var kind = IsSection(path) ? "section" : "folder";
        var saves = SavesInside(path).Count;
        SaveDialogs.Confirm($"Delete this {kind}?",
            saves == 0
                ? $"\"{LeafName(path)}\" has no saves in it."
                : $"\"{LeafName(path)}\" and its {(saves == 1 ? "1 save" : saves + " saves")} will be gone for good.",
            "Delete", () =>
            {
                if (!SaveStore.DeleteFolder(path)) GameStateManager.Notify($"Couldn't delete that {kind}.");
                GoTo(IsSection(path) ? SaveStore.DefaultFolder : ParentOf(path));
            });
    }

    private void ShowSave(SaveRef save)
    {
        var page = NewPage("Save");
        _grid = null;
        var data = save.Data;
        var towers = GameStateManager.RealTowers(data);

        const float mapHeight = Height - 160, mapWidth = 2030;
        var frame = Kit.Box(page, new Info("MapFrame", -Width / 2 + 80 + mapWidth / 2, 0, mapWidth, mapHeight), Kit.DarkInset);
        var map = frame.AddPanel(new Info("MapArea", 0, 0, mapWidth - 50, mapHeight - 50));
        Kit.MapPicture(map, new Info("Map", InfoPreset.FillParent), data.Map);
        DrawTowers(map, towers, mapWidth - 50, mapHeight - 50);

        const float x = 1050, w = 1240, top = Height / 2;
        Kit.Text(page, new Info("Name", x - 90, top - 150, w - 200, 170), save.DisplayName, 120,
            align: TextAlignmentOptions.Left);
        page.AddButton(new Info("Back", x + w / 2 - 80, top - 150, 170), VanillaSprites.BackBtn, Kit.Safe(ShowGrid));

        var kind = Kit.ModeName(data);
        var where = Kit.MapName(data.Map) + (string.IsNullOrEmpty(data.Difficulty) ? "" : $", {data.Difficulty}");
        if (kind != "" && kind != data.Difficulty) where += $", {kind}";
        Kit.Text(page, new Info("Where", x, top - 275, w - 20, 90), where, 62, Kit.Cream, TextAlignmentOptions.Left);

        var stats = Kit.Box(page, new Info("Stats", x, top - 640, w, 590), Kit.Inset);
        Stat(stats, 0, VanillaSprites.StartRoundIcon, "Round", data.Round.ToString("N0"), w);
        Stat(stats, 1, VanillaSprites.CoinIcon, "Cash", "$" + ((long) data.Cash).ToString("N0"), w);
        Stat(stats, 2, VanillaSprites.LivesIcon, "Lives", ((long) data.Lives).ToString("N0"), w);
        Stat(stats, 3, VanillaSprites.MonkeysIcon, "Towers", towers.Count.ToString("N0"), w);

        Kit.Button(page, new Info("Play", x, -245, w, 400), VanillaSprites.GreenBtnLong, "Play", 210, () => Launcher.Play(data));

        const float small = 595, row1 = -560, row2 = -745;
        Kit.Button(page, new Info("Share", x - 322, row1, small, 175), VanillaSprites.BlueBtnLong, "Share", 76,
            () => SaveDialogs.Share(save));
        Kit.Button(page, new Info("Rename", x + 322, row1, small, 175), VanillaSprites.BlueBtnLong, "Rename", 76,
            () => SaveDialogs.AskName("Rename Save", save.DisplayName, "Rename", name =>
            {
                var renamed = SaveStore.Rename(save, name);
                if (renamed != null) ShowSave(renamed);
            }));
        Kit.Button(page, new Info("Move", x - 322, row2, small, 175), VanillaSprites.BlueBtnLong, "Move", 76,
            () => SaveDialogs.PickFolder("Move Save To", folder =>
            {
                if (SaveStore.MoveSave(save, folder) != null) GoTo(folder);
            }));
        Kit.Button(page, new Info("Delete", x + 322, row2, small, 175), VanillaSprites.RedBtnLong, "Delete", 76,
            () => SaveDialogs.Confirm("Delete this save?", $"\"{save.DisplayName}\" will be gone for good.", "Delete", () =>
            {
                SaveStore.Delete(save);
                ShowGrid();
            }));
    }

    private static void Stat(ModHelperPanel panel, int row, string icon, string name, string value, float width)
    {
        var y = 205 - row * 137;
        var image = panel.AddImage(new Info(name + "Icon", -width / 2 + 100, y, 105), icon);
        image.Image.preserveAspect = true;
        image.Image.raycastTarget = false;
        Kit.Text(panel, new Info(name, -170, y, 520, 100), name, 70, Kit.Cream, TextAlignmentOptions.Left);
        Kit.Text(panel, new Info(name + "Value", width / 2 - 340, y, 590, 120), value, row == 0 ? 110 : 84,
            align: TextAlignmentOptions.Right);
    }

    private static void DrawTowers(ModHelperPanel map, List<GameStateManager.RealTower> towers, float width, float height)
    {
        const float edgeX = 150, edgeY = 116;
        var size = towers.Count > 60 ? 115 : towers.Count > 25 ? 145 : 185;

        foreach (var tower in towers.OrderBy(t => t.Saved.Y))
        {
            var portrait = Kit.HasPicture(tower.Model.portrait) ? tower.Model.portrait : tower.Model.icon;
            if (!Kit.HasPicture(portrait)) continue;

            var x = Mathf.Clamp(tower.Saved.X / edgeX, -0.97f, 0.97f) * width / 2;
            var y = -Mathf.Clamp(tower.Saved.Y / edgeY, -0.97f, 0.97f) * height / 2;
            var image = map.AddImage(new Info(tower.Model.baseId, x, y, size), "");
            image.Image.SetSprite(portrait);
            image.Image.preserveAspect = true;
            image.Image.raycastTarget = false;
        }
    }

    private readonly record struct DropTarget(RectTransform Rect, string Folder, bool IsCard)
    {
        public static implicit operator DropTarget((RectTransform rect, string folder) t) => new(t.rect, t.folder, false);
    }

    private readonly List<DropTarget> _dropTargets = new();
    private readonly List<object> _keepAlive = new();
    private ModHelperPanel _ghost;

    private void MakeDraggable(ModHelperComponent card, string label, Func<string, bool> move)
    {
        var trigger = card.gameObject.AddComponent<EventTrigger>();
        On(trigger, EventTriggerType.BeginDrag, _ =>
        {
            StopDrag();
            _ghost = Kit.Box(_root, new Info("Ghost", 0, 0, 620, 130), Kit.DarkInset);
            Kit.Text(_ghost, new Info("Text", InfoPreset.FillParent), label, 62);
        });
        On(trigger, EventTriggerType.Drag, pointer =>
        {
            if (_ghost != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(_root.RectTransform,
                    pointer.position, pointer.pressEventCamera, out var at))
                _ghost.transform.localPosition = new Vector3(at.x, at.y, 0);
        });
        On(trigger, EventTriggerType.EndDrag, pointer =>
        {
            var target = _dropTargets.FirstOrDefault(t => t.Rect != null && t.Rect != card.RectTransform &&
                RectTransformUtility.RectangleContainsScreenPoint(t.Rect, pointer.position, pointer.pressEventCamera));
            StopDrag();
            if (target.Rect == null) return;
            if (move(target.Folder)) ShowGrid();
            else GameStateManager.Notify("Can't move it there. That folder may already have one with the same name.");
        });
        On(trigger, EventTriggerType.Scroll, pointer =>
        {
            if (_grid != null) _grid.ScrollRect.OnScroll(pointer);
        });
    }

    private void On(EventTrigger trigger, EventTriggerType type, Action<PointerEventData> action)
    {
        Action<BaseEventData> handler = data =>
        {
            try { action(data.Cast<PointerEventData>()); }
            catch (Exception e)
            {
                ModHelper.Warning<Mod>(e);
                StopDrag();
            }
        };
        _keepAlive.Add(handler);
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(handler);
        trigger.triggers.Add(entry);
    }

    private void StopDrag()
    {
        if (_ghost != null) _ghost.gameObject.Destroy();
        _ghost = null;
    }
}
