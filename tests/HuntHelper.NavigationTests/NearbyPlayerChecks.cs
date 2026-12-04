using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using HuntHelper.Managers;
using HuntHelper.Utilities;

namespace HuntHelper.NavigationTests;

internal static class NearbyPlayerChecks
{
    private sealed record NonPlayer(ulong GameObjectId) : IBattleChara;
    private sealed class Conditions : ICondition
    {
        public ConditionFlag? Active { get; set; }
        public bool this[ConditionFlag flag] => flag == Active;
    }

    internal static void Run()
    {
        var client = new FakeClient();
        var player = new FakePlayerState();
        var condition = new Conditions();
        var self = new PlayerObject { GameObjectId = 1 };
        var objects = new FakeObjects { LocalPlayer = self };
        List<IBattleChara> actors = [new PlayerObject { GameObjectId = 1 }, new NonPlayer(2), new PlayerObject { GameObjectId = 3 }];
        var scans = 0;
        IEnumerable<IBattleChara> LoadedActors()
        {
            scans++;
            foreach (var actor in actors) yield return actor;
        }
        objects.PlayerObjects = LoadedActors();
        var counter = new NearbyPlayerCounter(client, player, condition, objects);
        void Expect(long now, string label, int expectedScans, bool open = true)
        {
            var actual = counter.Read(open, now);
            if (actual != label || scans != expectedScans)
                throw new Exception($"At {now}ms expected {label} in {expectedScans} scans, got {actual} in {scans}");
        }

        MapHelpers.CurrentInstance = 1;
        Expect(0, NearbyPlayerCounter.Unavailable, 0, open: false);
        Expect(0, "附近人数：1", 1);
        actors.Add(new PlayerObject { GameObjectId = 4 });
        Expect(0, "附近人数：1", 1);
        Expect(999, "附近人数：1", 1);
        Expect(1_000, "附近人数：2", 2);

        actors.Clear();
        player.CurrentWorld = new(200);
        Expect(1_010, "附近人数：0", 3);
        actors.Add(new PlayerObject { GameObjectId = 5 });
        client.TerritoryType++;
        Expect(1_020, "附近人数：1", 4);
        MapHelpers.CurrentInstance = 2;
        actors.Clear();
        Expect(1_030, "附近人数：0", 5);

        condition.Active = ConditionFlag.BetweenAreas;
        Expect(1_040, NearbyPlayerCounter.Unavailable, 5);
        condition.Active = ConditionFlag.BetweenAreas51;
        Expect(1_050, NearbyPlayerCounter.Unavailable, 5);
        condition.Active = null;
        objects.LocalPlayer = null;
        Expect(1_060, NearbyPlayerCounter.Unavailable, 5);
        objects.LocalPlayer = self;
        client.IsLoggedIn = false;
        Expect(1_070, NearbyPlayerCounter.Unavailable, 5);
        client.IsLoggedIn = true;
        Expect(1_080, "附近人数：0", 6);
        Expect(1_090, NearbyPlayerCounter.Unavailable, 6, open: false);
        Expect(1_100, "附近人数：0", 7);
        actors.Add(new PlayerObject { GameObjectId = 6 });
        client.MapId++;
        Expect(1_110, "附近人数：1", 8);
        objects.LocalPlayer = new PlayerObject { GameObjectId = 0 };
        Expect(1_120, NearbyPlayerCounter.Unavailable, 8);
        MapHelpers.CurrentInstance = 1;
    }
}
