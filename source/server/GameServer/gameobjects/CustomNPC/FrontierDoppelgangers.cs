using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DOL.AI.Brain;
using DOL.Events;
using DOL.GS.ServerProperties;

namespace DOL.GS
{
    /// <summary>
    /// Puts doppelgangers, which are worth realm points, into one frontier mountain zone of each realm when the
    /// server starts. They stand where ordinary monsters already spawn, so the ground is known to be valid.
    /// Nothing is written to the database.
    /// </summary>
    public static class FrontierDoppelgangers
    {
        private static readonly Logging.Logger log = Logging.LoggerManager.Create(MethodBase.GetCurrentMethod().DeclaringType);

        private const ushort FrontierRegion = 163;
        private static readonly string[] ZoneNames = { "Pennine Mountains", "Jamtland Mountains", "Breifine" };
        private const int MinimumSpacing = 2500;
        private const int KeepClearance = 5000;
        private const int RespawnMilliseconds = 10 * 60 * 1000;

        [GameServerStartedEvent]
        public static void Start(DOLEvent e, object sender, EventArgs args)
        {
            int perZone = Properties.DOPPELGANGER_FRONTIER_COUNT;

            if (perZone <= 0)
                return;

            var keeps = GameServer.KeepManager.GetKeepsOfRegion(FrontierRegion).ToList();
            List<GameNPC> monsters = WorldMgr.GetNPCsByType(typeof(GameNPC), eRealm.None, FrontierRegion)
                .Where(npc => npc is not Doppelganger && npc.CurrentZone != null && (npc.Flags & GameNPC.eFlags.FLYING) == 0)
                .ToList();

            foreach (string zoneName in ZoneNames)
            {
                var spots = monsters.Where(npc => npc.CurrentZone.Description == zoneName &&
                        keeps.All(keep => !IsNear(npc, keep.X, keep.Y, KeepClearance)))
                    .OrderBy(_ => Util.Random(1000000))
                    .ToList();
                var taken = new List<GameNPC>();

                foreach (GameNPC spot in spots)
                {
                    if (taken.Count >= perZone)
                        break;

                    if (taken.Any(other => IsNear(spot, other.X, other.Y, MinimumSpacing)))
                        continue;

                    if (Spawn(spot))
                        taken.Add(spot);
                }

                log.Info($"Frontier doppelgangers: {taken.Count} of {perZone} placed in {zoneName}.");
            }
        }

        private static bool IsNear(GameNPC npc, int x, int y, int distance) =>
            Math.Abs(npc.X - x) < distance && Math.Abs(npc.Y - y) < distance;

        private static bool Spawn(GameNPC spot)
        {
            Doppelganger doppelganger = new()
            {
                CurrentRegion = spot.CurrentRegion,
                X = spot.X,
                Y = spot.Y,
                Z = spot.Z,
                Heading = spot.Heading,
                Realm = eRealm.None,
                Level = 50,
                RoamingRange = 500,
                RespawnInterval = RespawnMilliseconds,
                LoadedFromScript = true
            };

            doppelganger.SetStats();
            doppelganger.Health = doppelganger.MaxHealth;

            if (doppelganger.Brain is StandardMobBrain brain)
            {
                brain.AggroLevel = 100;
                brain.AggroRange = 500;
            }

            return doppelganger.AddToWorld();
        }
    }
}
