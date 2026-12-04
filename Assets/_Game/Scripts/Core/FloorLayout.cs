using System.Collections.Generic;
using UnityEngine;

namespace DearOcean
{
    // Floor 1 since 2026-12-04, the user's pick of four, laid out as in the picture (art/mockups/2026-12-04/overview_2.png;
    // the user asked for the same structure): one round terrace, the main tank in the middle, ten freestanding tanks
    // round it: four glass drums (small), two boxes with rounded corners at the sides (medium), two long boxes at the
    // back wall and two curved tanks at the front sides (large). The way in is on the south, the side the map camera
    // looks from. The terrace floor is y = 0, the garden round it lower. The 30 tanks of the old walled floor are gone:
    // Game.DropTanksOffFloor sends their items back to the bag.
    public static class Floor1
    {
        public const string HallName = "메인 해양관";
        public const float Radius = 11f; // the terrace floor, to the inside of its railing
        public const float MainTankRadius = 2.1f; // its glass; the planter reaches 1.2 m further

        public sealed class Slot
        {
            public string id, roomId, name, sizeId;
            public string shape; // "drum", "box" or "curve" (TankShell.Outline)
            public Vector3 ground; // floor point under the tank's centre
            public float yaw; // the front (-z) faces south at 0
        }

        // At `bearing` degrees (0 north, 90 east) and `r` metres from the middle
        static Slot S(string id, string name, string size, string shape, float bearing, float r, float yaw) => new Slot
        {
            id = id, roomId = "f1_hall", name = name, sizeId = size, shape = shape, yaw = yaw,
            ground = Quaternion.Euler(0, bearing, 0) * Vector3.forward * r,
        };

        // The three tanks every save began with keep their ids, names, sizes and contents. Facing: the back ones and the
        // side boxes turn to the middle and the camera, the curved ones bulge out to the railing, the drums face the way in.
        public static readonly IReadOnlyList<Slot> Slots = new[]
        {
            S("tank_a", "나의 작은 바다", "SMALL", "drum", -148, 6.8f, -20),
            S("hall_moon", "달빛 수조", "SMALL", "drum", 148, 6.8f, 20),
            S("hall_jelly", "해파리 수조", "SMALL", "drum", -28, 9.2f, -28),
            S("hall_tropic", "열대어 수조", "SMALL", "drum", 28, 9.2f, 28),
            S("tank_c", "푸른 대수조", "LARGE", "curve", -120.9f, 8.7f, 43.5f),
            S("hall_reef", "산호초 대수조", "LARGE", "curve", 120.9f, 8.7f, -43.5f),
            S("tank_b", "산호의 정원", "MEDIUM", "box", -76, 9.4f, -35),
            S("hall_kelp", "해초 숲", "MEDIUM", "box", 76, 9.4f, 35),
            S("hall_coast", "연안 수조", "LARGE", "box", -50, 9.3f, -45),
            S("hall_deep", "심해 수조", "LARGE", "box", 50, 9.3f, 45),
        };

        public static Slot SlotOf(string tankId)
        {
            foreach (var s in Slots) if (s.id == tankId) return s;
            return null;
        }

        // A tank's shape: its slot's, else a drum for a small tank and a box for the rest
        public static string ShapeOf(Tank tank) => SlotOf(tank.id)?.shape ?? (tank.sizeId == "SMALL" ? "drum" : "box");
    }
}
