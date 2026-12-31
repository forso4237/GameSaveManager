using System;
using System.Collections;
using System.Collections.Generic;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Testing;
using MelonLoader;
using UnityEngine;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Models.Towers.Behaviors;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Simulation.Towers.Behaviors;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Mod = GameSaveManager.GameSaveManager;

namespace GameSaveManager;

public static class GameStateManager
{
    private const int WaitFrames = 120;

    public static void Save(Action onSaved = null)
    {
        try
        {
            var save = Capture();
            if (save == null) return;
            SaveDialogs.OpenSave(save, onSaved);
        }
        catch (Exception e)
        {
            ModHelper.Error<Mod>(e);
            Notify("Save failed - see the MelonLoader console for details.");
        }
    }

    public static SavedGame Capture()
    {
        try
        {
            if (InGame.instance == null || InGame.Bridge == null)
            {
                Notify("Can't save - you need to be in a game.");
                return null;
            }

            var save = new SavedGame
            {
                Cash = InGame.instance.GetCash(),
                Lives = InGame.instance.GetHealth()
            };

            foreach (var tts in InGame.instance.GetAllTowerToSim())
            {
                var tower = tts?.tower;
                var model = tower?.towerModel;
                if (model == null || IsSpawned(model)) continue;

                var pos = tower.Position.ToVector2();

                save.Towers.Add(new SavedTower
                {
                    BaseId = model.baseId,
                    FullName = model.name,
                    X = pos.x,
                    Y = pos.y,
                    IsHero = model.IsHero(),
                    IsParagon = model.isParagon,
                    Tier0 = TierAt(model, 0),
                    Tier1 = TierAt(model, 1),
                    Tier2 = TierAt(model, 2),
                    Paragon = model.isParagon ? ReadParagon(tower) : null
                });
            }

            CaptureContext(save);
            return save;
        }
        catch (Exception e)
        {
            ModHelper.Error<Mod>(e);
            Notify("Save failed - see the MelonLoader console for details.");
            return null;
        }
    }

    public static void CommitSave(SavedGame save, string folder, string name)
    {
        try
        {
            var r = SaveStore.Write(folder, name, save);
            if (r != null)
                Notify($"Saved \"{r.DisplayName}\" to {r.Folder}: " +
                       $"{save.Towers.Count} towers, ${(long)save.Cash}, {(long)save.Lives} lives.");
            else
                Notify("Save failed - see the MelonLoader console for details.");
        }
        catch (Exception e)
        {
            ModHelper.Error<Mod>(e);
            Notify("Save failed - see the MelonLoader console for details.");
        }
    }

    public static string DefaultSaveName(SavedGame s)
    {
        try
        {
            if (s != null && !string.IsNullOrEmpty(s.Map))
                return s.Round > 0 ? $"{Kit.MapName(s.Map)} R{s.Round}" : Kit.MapName(s.Map);
        }
        catch { }
        return "Save " + DateTime.Now.ToString("MMM d HH:mm");
    }

    public static void Load() => QuickLoad();

    public static void QuickLoad()
    {
        try
        {
            if (InGame.instance == null || InGame.Bridge == null)
            {
                Notify("Can't load - start/enter a game first, then load.");
                return;
            }

            var recent = SaveStore.MostRecent();
            if (recent == null)
            {
                Notify("No saves yet. Press save (F6) to make one first.");
                return;
            }

            Notify($"Quick-loading most recent: \"{recent.DisplayName}\" ({recent.Folder}).");
            Launcher.Play(recent.Data);
        }
        catch (Exception e)
        {
            ModHelper.Error<Mod>(e);
            Notify("Load failed - see the MelonLoader console for details.");
        }
    }

    public static void LoadGame(SavedGame save)
    {
        try
        {
            if (save == null)
            {
                Notify("That save couldn't be read.");
                return;
            }
            if (InGame.instance == null || InGame.Bridge == null)
            {
                Notify("Can't load - start/enter a game first, then load.");
                return;
            }

            MelonCoroutines.Start(LoadRoutine(save));
        }
        catch (Exception e)
        {
            ModHelper.Error<Mod>(e);
            Notify("Load failed - see the MelonLoader console for details.");
        }
    }

    public static bool ImportCode(string code, string folder)
    {
        try
        {
            var save = SaveCodec.Decode(code);
            if (save == null)
            {
                Notify("That code isn't valid - make sure you copied the whole thing.");
                return false;
            }

            var name = string.IsNullOrWhiteSpace(save.Name) ? DefaultSaveName(save) : save.Name;
            var r = SaveStore.Write(folder, name, save, true);
            if (r != null)
            {
                Notify($"Imported \"{r.DisplayName}\" into {r.Folder}.");
                return true;
            }

            Notify("Import failed - see the MelonLoader console for details.");
            return false;
        }
        catch (Exception e)
        {
            ModHelper.Error<Mod>(e);
            Notify("Import failed - see the MelonLoader console for details.");
            return false;
        }
    }

    private static IEnumerator LoadRoutine(SavedGame save)
    {
        var towers = new List<(SavedTower Saved, TowerModel Model, bool IsBase)>();
        foreach (var st in save.Towers)
        {
            if (st == null) continue;
            var model = FindModel(st, out bool isBase);
            if (model == null || !IsSpawned(model)) towers.Add((st, model, isBase));
        }
        int total = towers.Count;

        Notify($"Loading \"{(string.IsNullOrEmpty(save.Name) ? "save" : save.Name)}\" ({total} towers)...");

        var bridge = InGame.Bridge;
        bool wasImmediate = bridge.IsImmediateMode;
        bool immediate = !InGame.instance.IsCoop;
        int placed = 0;

        try
        {
            if (immediate) bridge.IsImmediateMode = true;

            ClearExistingTowers();
            yield return null;

            GiveTempCash();
            yield return null;

            foreach (var (st, model, placedFromBase) in towers)
            {
                if (InGame.instance == null || InGame.Bridge == null) yield break;

                var tower = PlaceTower(st, model, out bool requested);
                yield return null;

                for (int frame = 0; tower == null && requested && !immediate && frame < WaitFrames; frame++)
                {
                    tower = FindTowerAt(st);
                    if (tower == null) yield return null;
                }

                if (tower == null)
                {
                    ModHelper.Warning<Mod>($"Couldn't place {st.FullName ?? st.BaseId} at ({st.X:0.#}, {st.Y:0.#}).");
                    continue;
                }
                placed++;
                if (st.Paragon != null) RestoreParagon(tower, st.Paragon);

                if (placedFromBase && !st.IsHero && !st.IsParagon)
                {
                    for (int path = 0; path < 3; path++)
                    {
                        int target = TierForPath(st, path);
                        for (int tier = 0; tier < target; tier++)
                        {
                            DoUpgrade(tower, path);
                            yield return new WaitForSeconds(0.05f);
                        }
                    }
                }
            }

            SetCashAndLives(save);
            RestoreRound(save);
        }
        finally
        {
            try { bridge.IsImmediateMode = wasImmediate; }
            catch (Exception e) { ModHelper.Warning<Mod>(e); }
        }

        string roundNote = save.Round > 0 ? $", round {save.Round}" : "";
        string start = placed == total
            ? "Done."
            : $"{total - placed} towers couldn't be placed (see the MelonLoader console).";
        Notify($"{start} Restored {placed}/{total} towers, " +
               $"${(long)save.Cash}, {(long)save.Lives} lives{roundNote}.");
    }

    private static Tower FindTowerAt(SavedTower st)
    {
        try
        {
            foreach (var tts in InGame.instance.GetAllTowerToSim())
            {
                var tower = tts?.tower;
                if (tower?.towerModel == null || tower.towerModel.baseId != st.BaseId) continue;

                var pos = tower.Position.ToVector2();
                if (Math.Abs(pos.x - st.X) < 0.1f && Math.Abs(pos.y - st.Y) < 0.1f) return tower;
            }
        }
        catch (Exception e) { ModHelper.Warning<Mod>(e); }
        return null;
    }

    private static SavedParagon ReadParagon(Tower tower)
    {
        try
        {
            var paragon = tower.entity.GetBehavior<ParagonTower>();
            if (paragon == null) return null;

            var info = paragon.investmentInfo;
            return new SavedParagon
            {
                Degree = (int) paragon.GetCurrentDegree(),
                Pops = info.powerFromPops,
                Money = info.powerFromMoneySpent,
                LowerTiers = info.powerFromNonTier5Tiers,
                Tier5s = info.powerFromTier5Count,
                Bonus = info.powerFromBonus,
                Total = info.totalInvestment
            };
        }
        catch (Exception e)
        {
            ModHelper.Warning<Mod>(e);
            return null;
        }
    }

    private static void RestoreParagon(Tower tower, SavedParagon saved)
    {
        try
        {
            var paragon = tower.entity.GetBehavior<ParagonTower>();
            if (paragon == null) return;

            var info = paragon.investmentInfo;
            info.powerFromPops = saved.Pops;
            info.powerFromMoneySpent = saved.Money;
            info.powerFromNonTier5Tiers = saved.LowerTiers;
            info.powerFromTier5Count = saved.Tier5s;
            info.powerFromBonus = saved.Bonus;
            info.totalInvestment = saved.Total;
            paragon.investmentInfo = info;
            paragon.UpdateDegree();

            var degree = (int) paragon.GetCurrentDegree();
            var name = tower.towerModel.baseId;
            if (degree == saved.Degree) ModHelper.Msg<Mod>($"{name} paragon is back at degree {degree}.");
            else ModHelper.Warning<Mod>($"{name} paragon should be degree {saved.Degree}, but it's {degree}.");
        }
        catch (Exception e) { ModHelper.Warning<Mod>(e); }
    }

    private static void GiveTempCash()
    {
        try { InGame.instance.AddCash(1_000_000_000); }
        catch (Exception e) { ModHelper.Warning<Mod>(e); }
    }

    private static bool IsSpawned(TowerModel model) =>
        model.isSubTower || model.HasBehavior<DroneIdleModel>();

    private static TowerModel FindModel(SavedTower st, out bool isBase)
    {
        isBase = false;
        try
        {
            var gameModel = InGame.instance != null ? InGame.instance.GetGameModel() : Game.instance.model;
            if (gameModel == null) return null;

            TowerModel model = null;
            if (!string.IsNullOrEmpty(st.FullName))
                model = gameModel.GetTowerWithName(st.FullName);

            if (model == null && !string.IsNullOrEmpty(st.BaseId))
            {
                model = gameModel.GetTower(st.BaseId);
                isBase = true;
            }
            return model;
        }
        catch (Exception e)
        {
            ModHelper.Warning<Mod>(e);
            return null;
        }
    }

    public readonly record struct RealTower(SavedTower Saved, TowerModel Model);

    public static List<RealTower> RealTowers(SavedGame save)
    {
        var result = new List<RealTower>();
        foreach (var st in save.Towers)
        {
            if (st == null) continue;
            var model = FindModel(st, out _);
            if (model != null && !IsSpawned(model)) result.Add(new RealTower(st, model));
        }
        return result;
    }

    private static Tower PlaceTower(SavedTower st, TowerModel model, out bool requested)
    {
        requested = false;
        if (model == null) return null;
        try
        {
            requested = true;
            var tts = ModTest.CreateTowerAt(InGame.Bridge, new Vector2(st.X, st.Y), model, true, true, -1);
            return tts?.tower;
        }
        catch (Exception e)
        {
            ModHelper.Warning<Mod>(e);
            return null;
        }
    }

    private static void DoUpgrade(Tower tower, int path)
    {
        try
        {
            if (tower != null) ModTest.UpgradeTower(InGame.Bridge, tower, path);
        }
        catch (Exception e)
        {
            ModHelper.Warning<Mod>(e);
        }
    }

    private static void SetCashAndLives(SavedGame save)
    {
        try
        {
            InGame.instance.SetCash(save.Cash);

            double cur = InGame.instance.GetHealth();
            if (save.Lives > cur) InGame.instance.AddMaxHealth(save.Lives - cur);
            InGame.instance.SetHealth(save.Lives);
        }
        catch (Exception e)
        {
            ModHelper.Warning<Mod>(e);
        }
    }

    private static void ClearExistingTowers()
    {
        try
        {
            var towers = new List<Tower>();
            foreach (var tts in InGame.instance.GetAllTowerToSim())
            {
                var t = tts?.tower;
                if (t != null) towers.Add(t);
            }
            if (towers.Count > 0) InGame.instance.SellTowers(towers);
        }
        catch (Exception e) { ModHelper.Warning<Mod>(e); }
    }

    private static void RestoreRound(SavedGame save)
    {
        try
        {
            if (save.Round > 0) InGame.instance.SetRound(save.Round - 1);
        }
        catch (Exception e) { ModHelper.Warning<Mod>(e); }
    }

    private static int TierAt(TowerModel model, int path)
    {
        try
        {
            if (model?.tiers == null) return 0;
            if (path < 0 || path >= model.tiers.Length) return 0;
            return model.tiers[path];
        }
        catch { return 0; }
    }

    private static int TierForPath(SavedTower st, int path)
    {
        return path switch
        {
            0 => st.Tier0,
            1 => st.Tier1,
            2 => st.Tier2,
            _ => 0
        };
    }

    private static void CaptureContext(SavedGame save)
    {
        save.SavedAtUtc = DateTime.UtcNow;
        try
        {
            var cur = InGameData.CurrentGame;
            if (cur != null)
            {
                save.Map = cur.selectedMap;
                save.Difficulty = cur.selectedDifficulty;
                save.Mode = cur.selectedMode;
            }
        }
        catch (Exception e) { ModHelper.Warning<Mod>(e); }

        try { save.Round = InGame.Bridge.GetCurrentRound() + 1; }
        catch { save.Round = 0; }
    }

    public static void Notify(string msg)
    {
        ModHelper.Msg<Mod>(msg);
        try { Il2CppAssets.Scripts.Unity.Game.instance?.ShowMessage(msg); }
        catch { }
    }
}
