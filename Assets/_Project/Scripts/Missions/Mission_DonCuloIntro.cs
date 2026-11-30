using System.Collections;
using System.Collections.Generic;
using SundownCounty.Cinematics;
using SundownCounty.Combat;
using SundownCounty.NPC;
using UnityEngine;
using UnityEngine.AI;

namespace SundownCounty.Missions
{
    /// <summary>
    /// Mission 1 — "Don Culo: Get the Dog".
    /// Ring door 28 → cutscene → drive to the pet store → take the dog → drive to the Perros crew's house →
    /// let the dog out at the doorstep → beat up the 3 crew members → return to Don Culo for $300.
    /// Checkpoints: 0 start, 1 after cutscene, 2 dog collected, 3 fight started, 4 return.
    /// </summary>
    public class Mission_DonCuloIntro : MissionBase
    {
        public DogCompanion dog;
        public GameObject enemyPrefab;
        public GameObject donAtDoor;               // Don Culo standing in his doorway for the payoff
        public SpeechBubble donBubble;
        public SundownCounty.World.SimpleInteractable releaseDogPoint;

        public int EnemiesDefeated { get; private set; }
        public IReadOnlyList<EnemyBrawler> Enemies => enemies;
        readonly List<EnemyBrawler> enemies = new List<EnemyBrawler>();

        void Reset() { missionId = "doncul_intro"; title = "Don Culo: Get the Dog"; reward = 300; }

        protected override IEnumerator Run(int from)
        {
            Vector3 door = Loc("doncul_door", new Vector3(-79, 0.15f, 64));
            Vector3 pet = Loc("pet_store", new Vector3(-2, 0.15f, -81.5f));
            Vector3 dogSpot = Loc("pet_store_dog", new Vector3(-1, 0.15f, -80.5f));
            Vector3 rival = Loc("rival_house_door", new Vector3(-58, 0.15f, 100.3f));
            if (releaseDogPoint) releaseDogPoint.gameObject.SetActive(false);
            if (donAtDoor) donAtDoor.SetActive(false);

            if (from <= 0)
            {
                Checkpoint = 0; Step = 0;
                Objective("Go to the yellow Sunset Palms apartments and ring the bell at door 28.", door);
                yield return WaitInteraction("doorbell_28");
                mgr.SetMarker(null); mgr.SetObjective("");
                var cs = CutsceneDirector.Find("doncul_intro");
                if (cs) { cs.Play(); yield return WaitCutscene("doncul_intro"); }
                Checkpoint = 1;
            }

            if (from <= 1)
            {
                Step = 1;
                if (dog) { dog.SetWaiting(dogSpot); dog.collectable = true; }
                Objective("Drive to the Paws & Claws pet store.", pet);
                yield return WaitNear(pet, 8f);
                Step = 2;
                Objective("Pick up the dog.", dog ? dog.transform.position + Vector3.up * 0.5f : dogSpot);
                bool got = false;
                if (dog) dog.Collected += () => got = true;
                while (!got && dog && dog.State == DogState.Waiting) yield return null;
                Checkpoint = 2;
            }

            if (from <= 2)
            {
                Step = 3;
                if (from == 2 && dog && mgr.Player) { dog.WarpTo(mgr.Player.transform.position - mgr.Player.transform.forward * 2f); }
                Objective("Take the dog to the Perros crew's house.", rival);
                yield return WaitNear(rival, 9f, () => dog && Vector3.Distance(dog.transform.position, mgr.Player.transform.position) < 14f);
                Step = 4;
                if (releaseDogPoint) releaseDogPoint.gameObject.SetActive(true);
                Objective("Get out and let the dog loose at the doorstep.", rival);
                // Player must be on foot at the door.
                yield return WaitInteraction("release_dog");
                if (releaseDogPoint) releaseDogPoint.gameObject.SetActive(false);
                if (dog) dog.Release(rival + Vector3.forward * 1.2f);
                yield return new WaitForSeconds(1.2f);
                Checkpoint = 3;
            }

            if (from <= 3)
            {
                Step = 5;
                SpawnEnemies(rival);
                Objective($"Beat up the Perros crew. (0/{enemies.Count})", null);
                while (EnemiesDefeated < enemies.Count)
                {
                    mgr.SetObjective($"Beat up the Perros crew. ({EnemiesDefeated}/{enemies.Count})");
                    yield return null;
                }
                Checkpoint = 4;
            }

            Step = 6;
            Objective("Return to Don Culo at door 28.", door);
            yield return WaitNear(door, 3.5f, () => mgr.Player.transform.parent == null);
            if (donAtDoor) donAtDoor.SetActive(true);
            if (donBubble) donBubble.Say("Mijo! You did it! Here's your cut. Now get outta here!", 4f);
            yield return new WaitForSeconds(1.5f);
            Step = 7;
            Pass();
            yield return new WaitForSeconds(4f);
            if (donAtDoor) donAtDoor.SetActive(false);
        }

        void SpawnEnemies(Vector3 door)
        {
            ClearEnemies();
            EnemiesDefeated = 0;
            if (!enemyPrefab) return;
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = door + new Vector3(-1.5f + i * 1.5f, 0, 1.0f); // spill out onto the porch
                if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) p = hit.position;
                var go = Instantiate(enemyPrefab, p, Quaternion.Euler(0, 180, 0));
                go.name = "PerrosCrew_" + i;
                var e = go.GetComponent<EnemyBrawler>();
                e.Defeated += _ => EnemiesDefeated++;
                e.Activate(mgr.Player ? mgr.Player.transform : null);
                enemies.Add(e);
            }
        }

        void ClearEnemies()
        {
            foreach (var e in enemies) if (e) Destroy(e.gameObject);
            enemies.Clear();
        }

        protected override void OnAbort()
        {
            ClearEnemies();
            if (releaseDogPoint) releaseDogPoint.gameObject.SetActive(false);
        }
    }
}
