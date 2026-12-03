using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>retail_sites.py: street addresses shared by the parcels, interiors and county atlas.</summary>
    public sealed class Address
    {
        public readonly string name;
        public readonly float x, z;
        public Address(string name, float x, float z) { this.name = name; this.x = x; this.z = z; }
        public Vector2 Door => new Vector2(x + 9f, z);
        public bool Inside(float px, float pz) => Mathf.Abs(px - x) < 7.67f && -5.58f < pz - z && pz - z < 7.40f;
    }

    public static class Sites
    {
        public static readonly Address[] MARKETS =
        {
            new Address("Ocean Drive", 265f, -145f), new Address("Salt Flats", -535f, -224f),
            new Address("Palmetto Gardens", -407f, 96f), new Address("Port Meridian", -87f, -160f),
        };
        public static readonly Address BOUTIQUE = new Address("Mariposa", 201f, 96f);
        public static readonly HashSet<Vector2> RETAIL_LOTS = new HashSet<Vector2>
        {
            new Vector2(MARKETS[1].x - 9f, MARKETS[1].z), new Vector2(MARKETS[2].x - 9f, MARKETS[2].z),
            new Vector2(MARKETS[3].x - 9f, MARKETS[3].z), new Vector2(BOUTIQUE.x - 9f, BOUTIQUE.z),
        };

        // door28_sites.py: the three addresses used by Don's contract. Each entrance faces the south sidewalk.
        public static readonly Vector2 APARTMENT_LOT = new Vector2(192f, 224f);
        public static readonly Vector2 PET_LOT = new Vector2(-32f, 224f);
        public static readonly Vector2 HOUSE_LOT = new Vector2(-352f, 32f);
        public static readonly Vector2[] STORY_LOTS = { APARTMENT_LOT, PET_LOT, HOUSE_LOT };
        public const float AX = 192f, AZ = 224f - 14f;
        public static readonly Vector2 BELL = new Vector2(AX + 1.09f, AZ - 1.05f);
        public const string RING_BELL = "E  Ring doorbell 28";
        public static readonly Vector2 PET = new Vector2(PET_LOT.x + 1.9f, PET_LOT.y - 12.2f);

        // Club La Cueva replaces the Fuentes bungalow on the Calle Sol lot. The crew waits behind its alley door, beside the
        // dumpster. Door-local coordinates keep the bungalow choreography: +z leads into the back room, -z out into the alley,
        // +x is on the right when facing the door from the alley (north). The door itself faces east.
        public static readonly Vector2 CLUB_DOOR = new Vector2(HOUSE_LOT.x + .2f, HOUSE_LOT.y - 8f);
        public const float ALLEY_WEST = -351.8f, ALLEY_EAST = -347.2f, ALLEY_X = -349.5f, ALLEY_END = 40.5f;
        /// <summary>World heading of a door-local heading.</summary>
        public const float CLUB_TURN = -90f;
        public static Vector2 Club(float lx, float lz) => new Vector2(CLUB_DOOR.x - lz, CLUB_DOOR.y + lx);
        public static Vector3 Club3(float lx, float y, float lz) => new Vector3(CLUB_DOOR.x - lz, y, CLUB_DOOR.y + lx);
        public static Vector2 ClubLocal(float x, float z) => new Vector2(z - CLUB_DOOR.y, CLUB_DOOR.x - x);
        public static readonly Vector2 PORCH = Club(0, -1);
        public static readonly Vector2 CLUB_CURB = new Vector2(ALLEY_X, HOUSE_LOT.y - 25.5f);
        public static readonly Vector2 ALLEY_MOUTH = new Vector2(ALLEY_X, HOUSE_LOT.y - 20.5f);
        /// <summary>The club's recessed fire exit on the alley wall, north of the crew's door, and the step outside it.</summary>
        public static readonly Vector2 FIRE_DOOR = new Vector2(-352.75f, 33.2f), FIRE_STEP = new Vector2(-350.75f, 32.85f);

        /// <summary>The public landing spans both the green door and the button beside it.</summary>
        public static bool AtDoor28(County g)
        {
            if (g.mode != "play" || g.car != null || g.entry.target != null || g.down != null || g.respawnTime > 0 || g.pier.Riding)
                return false;
            float front = AZ - g.pz;
            return Mathf.Abs(g.px - AX) <= 3.4f && -.15f <= front && front <= 4.8f
                && Mathf.Abs(g.py - g.world.Ground(g.px, g.pz)) <= 2.1f;
        }

        public static Vector2 Curb(Vector2 lot) => new Vector2(lot.x, lot.y - 25.5f);
        public static Vector3 CinematicPoint(Vector3 p) => new Vector3(AX + p.x, .13f + p.y, AZ + p.z);
        public static bool IsStoryLot(float x, float z)
        {
            foreach (var l in STORY_LOTS) if (l.x == x && l.y == z) return true;
            return false;
        }
    }
}
