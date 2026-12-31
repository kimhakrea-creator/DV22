using System.Collections.Generic;
using DOL.AI.Brain;
using DOL.GS.ServerProperties;

namespace DOL.GS;

/// <summary>
/// A client stutters with many bots on screen, so each player is sent only the nearest
/// <c>bot_visible_limit</c> gamebots (with their pets). Party members, the player's own companions and bots
/// fighting the player are always sent. The others are still in the world; this client just doesn't have them.
/// </summary>
public static class BotVisibilityLimit
{
    // A bot the client already has counts as this much nearer, so two bots at about the same distance don't
    // take turns appearing and disappearing.
    private const int KeepBonus = 500;

    private static bool AlwaysSent(GamePlayer player, GameBot bot) =>
        bot.Owner == player || bot.Group != null && bot.Group == player.Group ||
        bot.TargetObject == player && (bot.IsAttacking || bot.IsCasting);

    /// <summary>The gamebot this NPC is, or belongs to as a pet; null for anything else.</summary>
    private static GameBot BotOf(GameNPC npc) =>
        npc as GameBot ?? (npc.Brain as IControlledBrain)?.GetLivingOwner() as GameBot;

    /// <summary>
    /// Takes the bots over the limit (and their pets) out of what the world update is about to send, and returns
    /// them; null when nothing was taken. The caller holds the player's NPC cache lock.
    /// </summary>
    public static HashSet<GameNPC> Trim(GamePlayer player, HashSet<GameNPC> inRange)
    {
        int limit = Properties.BOT_VISIBLE_LIMIT;
        if (limit <= 0)
            return null;

        List<(GameBot Bot, int Distance)> bots = new();
        foreach (GameNPC npc in inRange)
        {
            if (npc is GameBot bot && !AlwaysSent(player, bot))
            {
                int distance = player.GetDistanceTo(bot);
                if (player.PlayerObjectCache.NpcUpdateCache.ContainsKey(bot))
                    distance -= KeepBonus;
                bots.Add((bot, distance));
            }
        }
        if (bots.Count <= limit)
            return null;

        bots.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
        HashSet<GameNPC> dropped = new();
        for (int i = limit; i < bots.Count; i++)
            dropped.Add(bots[i].Bot);
        foreach (GameNPC npc in inRange)
        {
            if (npc is not GameBot && BotOf(npc) is { } owner && dropped.Contains(owner))
                dropped.Add(npc);
        }
        inRange.ExceptWith(dropped);
        return dropped;
    }

    /// <summary>
    /// Whether a packet outside the world update must not show this NPC to the player. Only the world update
    /// lets a new bot in, so a bot it has not sent stays unsent.
    /// </summary>
    public static bool Holds(GamePlayer player, GameNPC npc)
    {
        if (Properties.BOT_VISIBLE_LIMIT <= 0 || player == null || npc == null ||
            BotOf(npc) is not { } bot || AlwaysSent(player, bot))
            return false;
        lock (player.PlayerObjectCache.NpcUpdateCacheLock)
            return !player.PlayerObjectCache.NpcUpdateCache.ContainsKey(bot);
    }
}
