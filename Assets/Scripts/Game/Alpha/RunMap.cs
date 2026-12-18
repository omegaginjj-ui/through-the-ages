using System.Collections.Generic;
using System.Linq;
using TTA.Run;

namespace TTA.Game.Alpha
{
    public enum NodeKind { Fight, Elite, Event, Shop, Rest, Treasure, Boss }

    public sealed class MapNode
    {
        public int Row, Lane;
        public NodeKind Kind;
        public readonly List<MapNode> Next = new List<MapNode>();
        public readonly List<MapNode> Prev = new List<MapNode>();
        public bool Visited;
        public Enemies.EncounterBook.Group Group;    // fights, elites, boss
        public override string ToString() => $"{Kind}@{Row + 1}:{Lane}";
    }

    /// <summary>
    /// The act map (Game Design's Map tab, 2026-12-18): 3 lanes x 15 floors, boss on floor 16.
    /// Every node links straight up its lane; each floor gap adds 1-2 crossings between neighbouring lanes that
    /// never form an X. Floor 1 all fights, floor 8 all treasure, floor 15 all rest; the rest roll per-lane weights.
    /// </summary>
    public sealed class RunMap
    {
        public const int Lanes = 3;
        public const int Floors = 15;
        public static readonly string[] LaneNames = { "Safe Road", "Main Road", "Hollow Road" };
        /// <summary>Fight / Event / Elite / Shop / Rest per lane (left, middle, right).</summary>
        public static readonly int[][] LaneWeights = { new[] { 45, 20, 5, 15, 15 }, new[] { 50, 22, 10, 8, 10 }, new[] { 40, 26, 20, 8, 6 } };
        static readonly NodeKind[] WeightKinds = { NodeKind.Fight, NodeKind.Event, NodeKind.Elite, NodeKind.Shop, NodeKind.Rest };

        public readonly List<List<MapNode>> Rows = new List<List<MapNode>>();
        public MapNode Boss => Rows[Floors][0];
        public IEnumerable<MapNode> All => Rows.SelectMany(r => r);

        public RunMap(SeededRandom rng)
        {
            for (int r = 0; r < Floors; r++)
                Rows.Add(Enumerable.Range(0, Lanes).Select(l => new MapNode { Row = r, Lane = l }).ToList());
            Rows.Add(new List<MapNode> { new MapNode { Row = Floors, Lane = 1, Kind = NodeKind.Boss } });

            for (int r = 0; r < Floors - 1; r++)
            {
                for (int l = 0; l < Lanes; l++) Connect(Rows[r][l], Rows[r + 1][l]);
                // crossings: (from lane, to lane). Pick 1-2; 0->1 with 1->0, or 1->2 with 2->1, would be an X.
                var options = new List<(int, int)> { (0, 1), (1, 0), (1, 2), (2, 1) };
                rng.Shuffle(options);
                int want = rng.Range(1, 3);
                var picked = new List<(int a, int b)>();
                foreach (var o in options)
                {
                    if (picked.Count >= want) break;
                    if (picked.Any(p => p.a == o.Item2 && p.b == o.Item1)) continue;
                    picked.Add(o);
                }
                foreach (var (a, b) in picked) Connect(Rows[r][a], Rows[r + 1][b]);
            }
            foreach (var n in Rows[Floors - 1]) Connect(n, Boss);

            for (int r = 0; r < Floors; r++)
                for (int l = 0; l < Lanes; l++) Rows[r][l].Kind = Pick(r, l, rng);
            GuaranteeShop(3, 6, rng);      // floors 4-7
            GuaranteeShop(9, 12, rng);     // floors 10-13
        }

        static void Connect(MapNode a, MapNode b) { if (!a.Next.Contains(b)) { a.Next.Add(b); b.Prev.Add(a); } }

        MapNode Below(int r, int l) => r > 0 ? Rows[r - 1][l] : null;

        NodeKind Pick(int r, int l, SeededRandom rng)
        {
            int floor = r + 1;
            if (floor == 1) return NodeKind.Fight;
            if (floor == 8) return NodeKind.Treasure;
            if (floor == 15) return NodeKind.Rest;
            var below = Below(r, l);
            var weights = LaneWeights[l];
            var allowed = new List<(NodeKind k, int w)>();
            for (int i = 0; i < WeightKinds.Length; i++)
            {
                var k = WeightKinds[i];
                if ((k == NodeKind.Elite || k == NodeKind.Rest) && floor < 5) continue;
                if (k == NodeKind.Rest && floor == 14) continue;
                if (k == NodeKind.Shop && below?.Kind == NodeKind.Shop) continue;
                if (k == NodeKind.Elite && below?.Kind == NodeKind.Elite) continue;
                allowed.Add((k, weights[i]));
            }
            int roll = rng.Range(0, allowed.Sum(a => a.w));
            foreach (var (k, w) in allowed) { if (roll < w) return k; roll -= w; }
            return NodeKind.Fight;
        }

        void GuaranteeShop(int fromRow, int toRow, SeededRandom rng)
        {
            var band = Rows.Skip(fromRow).Take(toRow - fromRow + 1).SelectMany(x => x).ToList();
            if (band.Any(n => n.Kind == NodeKind.Shop)) return;
            var spots = band.Where(n => n.Kind == NodeKind.Fight || n.Kind == NodeKind.Event)
                .Where(n => Below(n.Row, n.Lane)?.Kind != NodeKind.Shop && (n.Row + 1 >= Floors || Rows[n.Row + 1][n.Lane].Kind != NodeKind.Shop)).ToList();
            if (spots.Count > 0) spots[rng.Range(0, spots.Count)].Kind = NodeKind.Shop;
        }
    }
}
