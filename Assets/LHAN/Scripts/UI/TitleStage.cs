using System.Collections.Generic;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Dungeon.Interactables;
using UnityEngine;

namespace LHAN.UI
{
    /// <summary>
    /// The picture behind the main menu: the real courtyard, with the four fighters waiting in front of the gate (GDD §6.6).
    /// It is the same place the hub loads next, so the menu and the game are one world.
    /// </summary>
    [RequireComponent(typeof(DungeonBuilder))]
    public sealed class TitleStage : MonoBehaviour
    {
        private static readonly Vector3[] Spots = { new Vector3(0.7f, 0f, 1.2f), new Vector3(2.5f, 0f, 0.3f), new Vector3(4.3f, 0f, 0.6f), new Vector3(6f, 0f, 1.6f) };
        private static readonly Vector3 Eye = new Vector3(0.4f, 1.95f, -5.6f), LookAt = new Vector3(0.7f, 1.55f, 2f);
        private static readonly string[] Order = { "h_rogue", "h_knight", "h_barbarian", "h_ranger" };
        private Camera view;

        private void Start()
        {
            view = Camera.main;
            var run = RunManager.Instance;
            if (run == null) return;
            var builder = GetComponent<DungeonBuilder>();
            builder.Build(RunManager.HubPlan(), run.FirstRecipe);
            DungeonPopulator.PopulateHub(builder.Rooms[0]);
            foreach (var npc in GetComponentsInChildren<Npc>()) npc.gameObject.SetActive(false);
            var heroes = run.Heroes;
            for (int i = 0; i < Spots.Length; i++)
            {
                var hero = System.Array.Find(heroes, h => h.id == Order[i]);
                if (hero != null) DungeonPopulator.SpawnHubHero(hero, Spots[i], Eye + Vector3.right * 1.5f, transform);
            }
            LateUpdate();
        }

        /// <summary>A slow sway, like a camera held by hand.</summary>
        private void LateUpdate()
        {
            if (view == null) return;
            float t = Time.unscaledTime;
            var eye = Eye + new Vector3(Mathf.Sin(t * 0.17f) * 0.35f, Mathf.Sin(t * 0.23f) * 0.08f, Mathf.Cos(t * 0.13f) * 0.2f);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(LookAt - eye));
        }
    }
}
