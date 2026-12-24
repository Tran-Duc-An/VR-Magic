using System;
using System.Collections.Generic;
using LHAN.Combat;
using UnityEngine;

namespace LHAN.Core
{
    /// <summary>
    /// What the player takes into a run: one skin, one melee and one ranged weapon (GDD §2.24). Ids are saved between sessions;
    /// an id that no longer exists falls back to the hero's own.
    /// </summary>
    public sealed class Loadout
    {
        public const string KeySkin = "LHAN.Skin.v1", KeyMelee = "LHAN.Melee.v1", KeyRanged = "LHAN.Ranged.v1";
        /// <summary>Tests save under other names, so a test that is cut off cannot change the player's choice.</summary>
        public static string KeyPrefix = string.Empty;
        private readonly SkinDef[] skins;
        private readonly WeaponDef[] melee, ranged;

        public Loadout(IEnumerable<SkinDef> allSkins, IEnumerable<WeaponDef> allWeapons)
        {
            var skinList = new List<SkinDef>(allSkins);
            skinList.RemoveAll(s => s == null || string.IsNullOrEmpty(s.id));
            skinList.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.id, b.id));
            skins = skinList.ToArray();
            var weapons = new List<WeaponDef>(allWeapons);
            weapons.RemoveAll(w => w == null || string.IsNullOrEmpty(w.id));
            weapons.Sort((a, b) => a.rarity != b.rarity ? a.rarity.CompareTo(b.rarity) : string.CompareOrdinal(a.id, b.id));
            melee = weapons.FindAll(w => w.kind == WeaponKind.Melee).ToArray();
            ranged = weapons.FindAll(w => w.kind == WeaponKind.Ranged).ToArray();
        }

        public SkinDef Skin { get; private set; }
        public WeaponDef Melee { get; private set; }
        public WeaponDef Ranged { get; private set; }
        public IReadOnlyList<SkinDef> Skins => skins;
        public IReadOnlyList<WeaponDef> MeleeWeapons => melee;
        public IReadOnlyList<WeaponDef> RangedWeapons => ranged;

        /// <summary>The hero's own look and weapons (§2.20).</summary>
        public void UseDefaults(HeroDef hero)
        {
            if (hero == null) return;
            Skin = Array.Find(skins, s => s.id == hero.id) ?? (skins.Length > 0 ? skins[0] : null);
            Melee = Pick(hero, WeaponKind.Melee) ?? First(melee);
            Ranged = Pick(hero, WeaponKind.Ranged) ?? First(ranged);
        }

        private static WeaponDef Pick(HeroDef hero, WeaponKind kind)
            => hero.activeWeapon != null && hero.activeWeapon.kind == kind ? hero.activeWeapon
                : hero.secondaryWeapon != null && hero.secondaryWeapon.kind == kind ? hero.secondaryWeapon : null;

        private static WeaponDef First(WeaponDef[] list) => list.Length > 0 ? list[0] : null;

        public void Load(HeroDef hero)
        {
            UseDefaults(hero);
            string skin = PlayerPrefs.GetString(KeyPrefix + KeySkin, string.Empty), a = PlayerPrefs.GetString(KeyPrefix + KeyMelee, string.Empty),
                b = PlayerPrefs.GetString(KeyPrefix + KeyRanged, string.Empty);
            Skin = Array.Find(skins, s => s.id == skin) ?? Skin;
            Melee = Array.Find(melee, w => w.id == a) ?? Melee;
            Ranged = Array.Find(ranged, w => w.id == b) ?? Ranged;
        }

        public void Save()
        {
            PlayerPrefs.SetString(KeyPrefix + KeySkin, Skin != null ? Skin.id : string.Empty);
            PlayerPrefs.SetString(KeyPrefix + KeyMelee, Melee != null ? Melee.id : string.Empty);
            PlayerPrefs.SetString(KeyPrefix + KeyRanged, Ranged != null ? Ranged.id : string.Empty);
            PlayerPrefs.Save();
        }

        public void Wear(SkinDef skin) { if (Array.IndexOf(skins, skin) >= 0) Skin = skin; }
        /// <summary>Exact gear by id, for a campaign soldier. False if something is missing.</summary>
        public bool Equip(string skinId, string meleeId, string rangedId)
        {
            var skin = Array.Find(skins, s => s.id == skinId);
            var a = Array.Find(melee, w => w.id == meleeId);
            var b = Array.Find(ranged, w => w.id == rangedId);
            Skin = skin ?? Skin;
            Melee = a ?? Melee;
            Ranged = b ?? Ranged;
            return skin != null && a != null && b != null;
        }

        public void StepSkin(int direction) => Skin = Step(skins, Skin, direction);
        public void StepMelee(int direction) => Melee = Step(melee, Melee, direction);
        public void StepRanged(int direction) => Ranged = Step(ranged, Ranged, direction);

        private static T Step<T>(T[] list, T current, int direction) where T : class
        {
            if (list.Length == 0) return current;
            int index = Mathf.Max(0, Array.IndexOf(list, current));
            return list[((index + direction) % list.Length + list.Length) % list.Length];
        }

        /// <summary>The weapon in hand at the start: heroes who fight at range start with the ranged one.</summary>
        public WeaponDef Active(HeroDef hero) => StartsRanged(hero) ? Ranged : Melee;
        public WeaponDef Secondary(HeroDef hero) => StartsRanged(hero) ? Melee : Ranged;
        private static bool StartsRanged(HeroDef hero) => hero != null && hero.activeWeapon != null && hero.activeWeapon.kind == WeaponKind.Ranged;
    }
}
