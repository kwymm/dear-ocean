using System;
using System.Collections.Generic;
using UnityEngine;

namespace DearOcean
{
    // Floor 1 of the aquarium, after the user's floor map (2026-12-03): one character per 2 m cell, north at the top.
    //   letters  halls and open areas (Halls)        .  corridor          ' '  outside
    //   +        doorway, never walled                ^ v  stairs up to 2F / down to B1 (closed for now)
    //   @        the atrium's main tank (a stand-in)  =  entrance
    //   1        small tank; 22 medium and 33 large are a pair of cells side by side along the wall.
    //            A tank stands with its back to the wall of its cell and faces into its hall.
    // Walls rise on every edge between different zones, except doorways and between open areas (corridor, atrium, lobby).
    public static class Floor1
    {
        public const float Cell = 2f, WallHeight = 3.6f, WallThickness = 0.3f;

        public static readonly string[] Map =
        {
            "                ^^^^                ",
            "                ^^^^                ",
            "AAAAAA........................DDDDDD",
            "2AAAAA..B22BB1BWW33WWC1CC22C..DDDDD2",
            "2AAAAA..BBBBBBBWWWWWWCCCCCCC..DDDDD2",
            "AAAAAA..BBBBBBBWWWWWWCCCCCCC..DDDDDD",
            "1AAAAA..BBBBBBBWWWWWWCCCCCCC..DDDDD1",
            "AAA+AA..BBB+BBBW++++WCCC+CCC..DD+DDD",
            "............OOOOOOOOOOOO............",
            "............OOOOOOOOOOOO............",
            "SSS1SS..EE1EOOOOOOOOOOOOP1PP..QQ1QQQ",
            "2SSSSS..2EEEOOOO@@@@OOOOPPP2..QQQQQ2",
            "2SSSS+..2EE+OOOO@@@@OOOO+PP2..+QQQQ2",
            "SSSSS+..EEE+OOOO@@@@OOOO+PPP..+QQQQQ",
            "1SSSSS..1EEEOOOO@@@@OOOOPPP1..QQQQQQ",
            "SSS1SS..EE1EOOOOOOOOOOOOPPPP..QQQQQQ",
            "............OOOOOOOOOOOO............",
            "............OOOOOOOOOOOO............",
            "FFF+FFKKK+KKKvvLLLLLLvvRRR+RRRXX+XXX",
            "2FFFFFKKKKKKKvvLLLLLLvvRRRRRRRXXXXX2",
            "2FFFFFKKKKKKKLLLLLLLLLLRRRRRRRXXXXX2",
            "FFFFFFKKKKKKKLLLLLLLLLLRRRRRRRXXXXXX",
            "FFFFFFKKKKKKKLLLLLLLLLLRRRRRRRXXXXXX",
            "FFF1FFK1K22KKLLLL==LLLLRR22R1RXX1XXX",
        };

        public static int Rows => Map.Length;
        public static int Cols => Map[0].Length;
        public static readonly Vector3 Start = new Vector3(0, 0, -17); // the lobby, facing the atrium

        public static readonly Dictionary<char, (string name, string note)> Halls = new Dictionary<char, (string, string)>
        {
            ['L'] = ("메인 로비", ""),
            ['O'] = ("중앙 아트리움", ""),
            ['.'] = ("복도", ""),
            ['W'] = ("대형 해양 수조관", ""),
            ['A'] = ("연안 생태관 A", "갯벌·해안 생물"),
            ['B'] = ("연안 생태관 B", "바위 해안"),
            ['C'] = ("연안 생태관 C", "해조숲"),
            ['D'] = ("연안 생태관 D", "켈프숲·다시마숲"),
            ['E'] = ("해양 생태계관", "다양한 바다 생물"),
            ['S'] = ("아열대 바다관", "난류 해역"),
            ['P'] = ("산호초관 A", "얕은 산호초"),
            ['Q'] = ("산호초관 B", "열대 산호초"),
            ['R'] = ("산호초관 C", "리프 월드"),
            ['F'] = ("수중 숲·초원관", "해초·해양 식물"),
            ['K'] = ("암초 생물관", "바위·서식지"),
            ['X'] = ("특수 해역관", "용암·수열 지대"),
        };

        // The three tanks every save began with keep their ids, names and contents in these slots (hall letter + order)
        static readonly Dictionary<string, (string id, string name)> Legacy = new Dictionary<string, (string, string)>
        {
            ["E1"] = ("tank_a", "나의 작은 바다"),
            ["P2"] = ("tank_b", "산호의 정원"),
            ["W1"] = ("tank_c", "푸른 대수조"),
        };

        static readonly (int dr, int dc)[] Steps = { (-1, 0), (1, 0), (0, -1), (0, 1) }; // north, south, west, east
        static readonly float[] FrontYaw = { 0, 180, -90, 90 }; // the tank's front (-z) turned away from a wall on that side

        public sealed class Slot
        {
            public string id, roomId, name, sizeId;
            public Vector3 ground; // floor point under the tank's centre
            public float yaw;
        }

        public static readonly IReadOnlyList<Slot> Slots = ReadSlots();

        public static Slot SlotOf(string tankId)
        {
            foreach (var s in Slots) if (s.id == tankId) return s;
            return null;
        }

        public static char At(int r, int c) => r < 0 || c < 0 || r >= Rows || c >= Cols ? ' ' : Map[r][c];
        public static float X(int c) => (c - Cols / 2f + 0.5f) * Cell;
        public static float Z(int r) => (Rows / 2f - r - 0.5f) * Cell;
        public static Vector3 Center(int r, int c) => new Vector3(X(c), 0, Z(r));

        public static bool CellAt(Vector3 p, out int r, out int c)
        {
            c = Mathf.FloorToInt(p.x / Cell + Cols / 2f);
            r = Mathf.FloorToInt(Rows / 2f - p.z / Cell);
            return r >= 0 && c >= 0 && r < Rows && c < Cols;
        }

        // A tank cell belongs to the hall letter most of its neighbours carry
        public static char Zone(int r, int c)
        {
            char ch = At(r, c);
            if (!char.IsDigit(ch)) return ch;
            char best = '.';
            int most = 0;
            foreach (var (dr, dc) in Steps)
            {
                char n = At(r + dr, c + dc);
                if (!char.IsLetter(n)) continue;
                int count = 0;
                foreach (var (er, ec) in Steps) if (At(r + er, c + ec) == n) count++;
                if (count > most) { best = n; most = count; }
            }
            return best;
        }

        static bool Open(char zone) => ".OL^v@=".IndexOf(zone) >= 0;

        public static bool Walled(int r1, int c1, int r2, int c2)
        {
            char a = At(r1, c1), b = At(r2, c2);
            if (a == ' ' || b == ' ') return a != b;
            if (a == '+' || b == '+') return false;
            char za = Zone(r1, c1), zb = Zone(r2, c2);
            return za != zb && !(Open(za) && Open(zb));
        }

        // Wall boxes (centre, size) on every walled cell edge, a run of edges along one line merged into one box
        public static List<(Vector3 center, Vector3 size)> Walls()
        {
            var walls = new List<(Vector3, Vector3)>();
            float y = WallHeight / 2;
            for (int r = 0; r <= Rows; r++) // the line north of row r
                for (int c = 0; c < Cols;)
                {
                    if (!Walled(r - 1, c, r, c)) { c++; continue; }
                    int start = c;
                    while (c < Cols && Walled(r - 1, c, r, c)) c++;
                    float x0 = X(start) - Cell / 2, x1 = X(c - 1) + Cell / 2;
                    walls.Add((new Vector3((x0 + x1) / 2, y, Z(r) + Cell / 2), new Vector3(x1 - x0 + WallThickness, WallHeight, WallThickness)));
                }
            for (int c = 0; c <= Cols; c++) // the line west of column c
                for (int r = 0; r < Rows;)
                {
                    if (!Walled(r, c - 1, r, c)) { r++; continue; }
                    int start = r;
                    while (r < Rows && Walled(r, c - 1, r, c)) r++;
                    float z0 = Z(start) + Cell / 2, z1 = Z(r - 1) - Cell / 2;
                    walls.Add((new Vector3(X(c) - Cell / 2, y, (z0 + z1) / 2), new Vector3(WallThickness, WallHeight, z0 - z1 + WallThickness)));
                }
            return walls;
        }

        // The name of the hall at a floor point; null in a doorway or off the walkable floor (the caller keeps the last one)
        public static string PlaceAt(Vector3 p)
        {
            if (!CellAt(p, out int r, out int c) || At(r, c) == '+') return null;
            return Halls.TryGetValue(Zone(r, c), out var h) ? h.name : null;
        }

        static List<Slot> ReadSlots()
        {
            var slots = new List<Slot>();
            var paired = new HashSet<(int, int)>();
            var perHall = new Dictionary<char, int>();
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    char ch = At(r, c);
                    if (!char.IsDigit(ch) || paired.Contains((r, c))) continue;
                    char zone = Zone(r, c);
                    int back = -1;
                    for (int i = 0; i < Steps.Length && back < 0; i++)
                    {
                        var (dr, dc) = Steps[i];
                        if (Zone(r + dr, c + dc) != zone && Zone(r - dr, c - dc) == zone) back = i;
                    }
                    if (back < 0 || !Halls.ContainsKey(zone)) throw new InvalidOperationException($"Floor1: the tank at row {r}, column {c} has no hall wall behind it");
                    string size = ch == '3' ? "LARGE" : ch == '2' ? "MEDIUM" : "SMALL";
                    var ground = Center(r, c);
                    if (ch != '1')
                    {
                        int pr = back < 2 ? r : r + 1, pc = back < 2 ? c + 1 : c; // the pair runs along the wall
                        if (At(pr, pc) != ch) throw new InvalidOperationException($"Floor1: the tank '{ch}' at row {r}, column {c} needs its pair along the wall");
                        paired.Add((pr, pc));
                        ground = (ground + Center(pr, pc)) / 2;
                    }
                    var (br, bc) = Steps[back];
                    float halfDepth = TankSpecs.Inner(size).z / 2 + 0.35f; // the shell reaches a little behind the water
                    ground += new Vector3(bc, 0, -br) * (Cell / 2 - WallThickness / 2 - halfDepth);
                    int n = perHall[zone] = perHall.TryGetValue(zone, out var k) ? k + 1 : 1;
                    var (id, name) = Legacy.TryGetValue($"{zone}{n}", out var old) ? old : ($"f1_{zone}{n}", $"{Halls[zone].name} {n}번");
                    slots.Add(new Slot { id = id, roomId = "f1_" + zone, name = name, sizeId = size, ground = ground, yaw = FrontYaw[back] });
                }
            return slots;
        }
    }
}
