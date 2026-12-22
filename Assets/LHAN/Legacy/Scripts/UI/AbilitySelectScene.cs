using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Ability select scene: pick starting element (right hand) and starting buff.
    /// IMGUI styled with SproutUI. Click an element chip to choose it; click a boon to take it;
    /// then click DESCEND to enter the dungeon.
    /// </summary>
    public class AbilitySelectScene : MonoBehaviour
    {
        private int selectedElementIndex = -1;
        private int selectedBuffIndex = -1;

        private void OnGUI()
        {
            float S(float v) => SproutUI.S(v);
            float w = Screen.width, h = Screen.height;

            SproutUI.Fill(new Rect(0f, 0f, w, h), SproutUI.Dim);

            float pad = S(24f);
            float cardW = Mathf.Min(w - pad * 2f, S(760f));
            float titleH = S(70f), subH = S(24f), sectionH = S(24f), pickH = S(140f), descH = S(34f), btnH = S(81f), hintH = S(24f);
            float cardH = pad + titleH + S(6f) + subH + S(16f) + sectionH + pickH + S(10f) + sectionH + pickH + S(16f) + descH + btnH + S(10f) + hintH + pad;
            var card = new Rect(Mathf.Round((w - cardW) * 0.5f), Mathf.Round((h - cardH) * 0.5f), cardW, cardH);
            SproutUI.Panel(card, true);

            float x = card.x + pad, cw = card.width - pad * 2f;
            float y = card.y + pad;
            SproutUI.Label(new Rect(x, y, cw, titleH), "CHOOSE YOUR LOADOUT", 3, TextAnchor.MiddleCenter, SproutUI.ButterText);
            y += titleH + S(6f);
            SproutUI.Label(new Rect(x, y, cw, subH), "PICK YOUR STARTING ELEMENT AND BOON", 1, TextAnchor.MiddleCenter, SproutUI.Ink);
            y += subH + S(16f);

            // ---------- Element row ----------
            SproutUI.Label(new Rect(x, y, cw, sectionH), "ELEMENT (RIGHT HAND)", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            y += sectionH;

            var elements = MakeElements();
            int nElem = Mathf.Min(6, elements.Count);
            float cg = S(10f);
            float cwElem = Mathf.Floor((cw - cg * (nElem - 1)) / nElem);
            for (int i = 0; i < nElem; i++)
            {
                var e = elements[i];
                bool sel = i == selectedElementIndex;
                var cr = new Rect(x + i * (cwElem + cg), y, cwElem, pickH);
                Color glow = e.glow;
                glow.a = 1f;
                SproutUI.Chip(cr, sel ? glow : glow * 0.4f, sel);
                SproutUI.Label(new Rect(cr.x + S(6f), cr.y + S(8f), cr.width - S(12f), S(24f)), e.displayName.ToUpperInvariant(), 2, TextAnchor.MiddleLeft, SproutUI.Ink);
                SproutUI.Label(new Rect(cr.x + S(6f), cr.y + S(32f), cr.width - S(12f), S(20f)), "SEAL × SWING", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                if (SproutUI.Button(cr, "", sel)) selectedElementIndex = i;
            }
            y += pickH + S(10f);

            // ---------- Buff row ----------
            SproutUI.Label(new Rect(x, y, cw, sectionH), "STARTING BOON (OPTIONAL)", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            y += sectionH;

            var buffs = new[]
            {
                MakeBuff("Iron Skin", new Color(0.2f, 0.5f, 0.8f), 30f, 1f, "More heart for the long halls."),
                MakeBuff("Firebrand", new Color(0.8f, 0.2f, 0.2f), 0f, 1.4f, "Spells hit harder."),
                MakeBuff("Swift Step", new Color(0.2f, 0.8f, 0.4f), 0f, 1f, "Crank turns into speed.")
            };
            int nBuff = buffs.Length;
            float cwBuff = Mathf.Floor((cw - cg * (nBuff - 1)) / nBuff);
            for (int i = 0; i < nBuff; i++)
            {
                var b = buffs[i];
                bool sel = i == selectedBuffIndex;
                var cr = new Rect(x + i * (cwBuff + cg), y, cwBuff, pickH);
                Color glow = b.element != null ? b.element.glow : SproutUI.Sky;
                glow.a = 1f;
                SproutUI.Chip(cr, sel ? glow : glow * 0.4f, sel);
                SproutUI.Label(new Rect(cr.x + S(6f), cr.y + S(8f), cr.width - S(12f), S(24f)), b.displayName.ToUpperInvariant(), 2, TextAnchor.MiddleLeft, SproutUI.Ink);
                SproutUI.Label(new Rect(cr.x + S(6f), cr.y + S(32f), cr.width - S(12f), S(46f)), b.flavor, 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                string stat = b.maxHealthAdd > 0f ? "+" + b.maxHealthAdd + " MAX HP" : (b.damageMul > 1f ? "DMG ×" + b.damageMul.ToString("0.0") : "BOON");
                SproutUI.Label(new Rect(cr.x + S(6f), cr.y + S(102f), cr.width - S(12f), S(20f)), stat, 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                if (SproutUI.Button(cr, "", sel)) selectedBuffIndex = i;
            }
            y += pickH + S(16f);

            // ---------- Descend button ----------
            SproutUI.Label(new Rect(x, y, cw, descH), selectedElementIndex < 0 ? "PICK AN ELEMENT TO DESCEND" : "CLICK DESCEND OR PRESS ENTER", 1, TextAnchor.MiddleCenter, selectedElementIndex < 0 ? SproutUI.Peach : SproutUI.Muted);
            y += descH;

            bool canDescend = selectedElementIndex >= 0;
            var btn = new Rect(Mathf.Round((w - btnH) * 0.5f), Mathf.Round(y), btnH, btnH);
            if (SproutUI.Button(btn, "DESCEND", canDescend)) GotoGame(elements[selectedElementIndex], selectedBuffIndex >= 0 ? buffs[selectedBuffIndex] : null);
            y += btnH + S(10f);
            SproutUI.Label(new Rect(x, y, cw, hintH), "OR PRESS  ESC  TO RETURN", 1, TextAnchor.MiddleCenter, SproutUI.Muted);

            if (Input.GetKeyDown(KeyCode.Escape))
                SceneManager.LoadScene("Assets/LHAN/Scenes/Start.unity");
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (canDescend) GotoGame(elements[selectedElementIndex], selectedBuffIndex >= 0 ? buffs[selectedBuffIndex] : null);
            }
        }

        private static List<ElementDef> MakeElements()
        {
            var list = new List<ElementDef>();
            list.Add(MakeElement("Water", new Color(0.2f, 0.5f, 0.8f)));
            list.Add(MakeElement("Fire", new Color(0.8f, 0.2f, 0.2f)));
            list.Add(MakeElement("Wind", new Color(0.2f, 0.8f, 0.4f)));
            list.Add(MakeElement("Earth", new Color(0.6f, 0.4f, 0.2f)));
            list.Add(MakeElement("Lightning", new Color(0.8f, 0.8f, 0.2f)));
            list.Add(MakeElement("Void", new Color(0.5f, 0.2f, 0.8f)));
            return list;
        }

        private static ElementDef MakeElement(string name, Color glow)
        {
            var e = ScriptableObject.CreateInstance<ElementDef>();
            e.displayName = name;
            e.glow = glow;
            return e;
        }

        private static BuffDef MakeBuff(string name, Color glow, float maxHealthAdd, float damageMul, string flavor)
        {
            var b = ScriptableObject.CreateInstance<BuffDef>();
            b.displayName = name;
            var element = ScriptableObject.CreateInstance<ElementDef>();
            element.displayName = name;
            element.glow = glow;
            b.element = element;
            b.maxHealthAdd = maxHealthAdd;
            b.damageMul = damageMul;
            b.flavor = flavor;
            return b;
        }

        private void GotoGame(ElementDef element, BuffDef startBuff)
        {
            var mgr = SceneFlowManager.Instance;
            if (mgr != null)
            {
                mgr.selectedElementName = element != null ? element.displayName : "Fire";
                if (startBuff != null)
                    mgr.activeBuffs.Add(startBuff.displayName);
            }
            SceneManager.LoadScene("Assets/LHAN/Scenes/LHAN.unity");
        }
    }
}
