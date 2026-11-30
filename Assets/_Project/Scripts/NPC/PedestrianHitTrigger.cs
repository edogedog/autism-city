using UnityEngine;

namespace SundownCounty.NPC
{
    /// <summary>Trigger volume around a character that detects being hit by cars or shoved by the player.
    /// Forwards to whichever brain is on the parent (civilian or mission enemy).</summary>
    public class PedestrianHitTrigger : MonoBehaviour
    {
        PedestrianAI ped;
        SundownCounty.Combat.EnemyBrawler brawler;
        SundownCounty.Police.PoliceOfficer officer;
        void Awake() { ped = GetComponentInParent<PedestrianAI>(); brawler = GetComponentInParent<SundownCounty.Combat.EnemyBrawler>(); officer = GetComponentInParent<SundownCounty.Police.PoliceOfficer>(); }
        void OnTriggerEnter(Collider other)
        {
            if (ped) ped.OnHitTrigger(other);
            if (brawler) brawler.OnHitTrigger(other);
            if (officer) officer.OnHitTrigger(other);
        }
    }
}
