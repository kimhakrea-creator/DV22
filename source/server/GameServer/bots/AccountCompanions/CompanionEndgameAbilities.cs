using System;
using System.Linq;
using System.Runtime.CompilerServices;
using DOL.AI.Brain;
using DOL.GS.Spells;

namespace DOL.GS
{
    /// <summary>
    /// Account companions use what their character earned at the end game: its realm abilities, the passives of its
    /// Master Level path and Champion path, and their active abilities in a fight. Called from the brain's think.
    /// The Sojourner, Spymaster and Convoker actives are left out (travel, traps and summons a bot has no judgement
    /// for); Stormlord has no abilities in this table; ground-targeted abilities need a player's ground target.
    /// </summary>
    public static class CompanionEndgameAbilities
    {
        private static readonly string[] ActivePaths = { "Banelord", "Battlemaster", "Perfecter", "Warlord" };
        private const int CheckMilliseconds = 2_000;
        private const int HurtPercent = 70;
        private const ushort CrowdRadius = 300;
        private const int CrowdSize = 10;

        private sealed class State
        {
            public long NextCheck;
            public (int Level, int RealmLevel) Granted;
        }

        private static readonly ConditionalWeakTable<GameBot, State> States = new();

        public static void Think(GameBot bot)
        {
            if (bot is not { IsAccountCompanion: true, IsAlive: true, ObjectState: GameObject.eObjectState.Active })
                return;
            State state = States.GetOrCreateValue(bot);
            long now = GameLoop.GameLoopTime;
            if (now < state.NextCheck)
                return;
            state.NextCheck = now + CheckMilliseconds;

            if (state.Granted != (bot.Level, bot.RealmLevel))
            {
                state.Granted = (bot.Level, bot.RealmLevel);
                AutonomousBotRealmAbilities.GrantCompanion(bot);
            }

            if (bot.Level < GamePlayer.MAX_LEVEL)
                return;

            string path = MasterLevelRules.CompanionPath(bot);
            int pathIndex = path == null ? -1 : Array.IndexOf(MasterLevelAbilities.Paths, path);
            bool used = false;
            for (int level = 1; pathIndex >= 0 && level <= bot.CompanionMLLevel; level++)
                used |= Handle(bot, MasterLevelAbilities.FirstId + pathIndex * 10 + level - 1, path, ActivePaths.Contains(path) && !used);

            string champion = ChampionRules.PathFor(bot.Realm);
            for (int level = 1; champion != null && level <= bot.CompanionChampionLevel; level++)
                used |= Handle(bot, ChampionAbilities.IdFor(bot.Realm, level), champion, !used);
        }

        /// <summary>Keeps a passive on the companion, or uses an active when it fits. True when one was used.</summary>
        private static bool Handle(GameBot bot, int id, string lineName, bool mayUse)
        {
            if (MasterLevelAbilities.For(id) is not { } ability || SkillBase.GetSpellByID(id) is not Spell spell)
                return false;
            SpellLine line = SkillBase.GetSpellLine(lineName);
            if (ability.Passive)
            {
                if (!bot.effectListComponent.GetSpellEffects(eEffect.MasterLevel)
                        .Any(effect => !effect.IsEnding && effect.SpellHandler.Spell.ID == id))
                {
                    var handler = new MasterLevelAbilityHandler(bot, spell, line);
                    ECSGameEffectFactory.Create(new(bot, 0, 1, handler), static (in i) => new MasterLevelEffect(i, permanent: true));
                }
                return false;
            }

            if (!mayUse || ability.Ground || bot.GetSkillDisabledDuration(spell) > 0)
                return false;
            if (ability.BreaksControl)
                return bot.IsCrowdControlled && MasterLevelAbilities.TryBreakFree(bot, spell, line);
            if (!bot.InCombat || bot.IsCrowdControlled || bot.IsCasting || bot.IsSitting)
                return false;

            // Area attacks are kept for a crowd: around the enemy for a strike that splashes, else around the companion.
            if (IsAreaAttack(ability) && !IsCrowded(bot, spell.Range > 0 ? bot.TargetObject as GameLiving : bot))
                return false;

            GameLiving target = ability.Positive ? FriendlyTarget(bot, spell, ability) : EnemyTarget(bot, spell);
            if (target == null)
                return false;

            // The cast request keeps the target it was made with, so the melee target goes straight back.
            GameObject before = bot.TargetObject;
            bot.TargetObject = target;
            bool started = bot.CastSpell(spell, line);
            bot.TargetObject = before;
            return started;
        }

        /// <summary>The Master Level and Champion actives that hit every enemy in an area.</summary>
        private static bool IsAreaAttack(MLAbility ability) => ability.Path switch
        {
            "Banelord" => ability.Level is 1 or 2 or 3 or 4 or 6 or 8 or 9,
            "Battlemaster" => ability.Level is 1 or 3 or 7 or 9 or 10,
            "Warlord" => ability.Level == 3,
            // Champion paths: every realm's CL10 burst, and the CL15 storms of Midgard and Hibernia.
            _ => ability.Path == ChampionRules.PathFor(eRealm.Albion) && ability.Level == 10 ||
                (ability.Path == ChampionRules.PathFor(eRealm.Midgard) || ability.Path == ChampionRules.PathFor(eRealm.Hibernia)) &&
                ability.Level is 10 or 15,
        };

        private static bool IsCrowded(GameBot bot, GameLiving center)
        {
            if (center == null)
                return false;
            int enemies = IsEnemy(bot, center) ? 1 : 0;
            foreach (GameNPC npc in center.GetNPCsInRadius(CrowdRadius))
            {
                if (npc != center && IsEnemy(bot, npc))
                    enemies++;
            }
            foreach (GamePlayer player in center.GetPlayersInRadius(CrowdRadius))
            {
                if (player != center && IsEnemy(bot, player))
                    enemies++;
            }
            return enemies >= CrowdSize;
        }

        private static bool IsEnemy(GameBot bot, GameLiving living) =>
            living != bot && living.IsAlive && GameServer.ServerRules.IsAllowedToAttack(bot, living, true) &&
            (bot.Brain as BotBrain)?.CanSeeStealthed(living) != false;

        /// <summary>
        /// A buff (it holds bonuses) is used as soon as a fight is on; a heal or restore waits for someone in the group
        /// to be hurt.
        /// </summary>
        private static GameLiving FriendlyTarget(GameBot bot, Spell spell, MLAbility ability)
        {
            if (ability.Mods.Length > 0)
                return bot;
            GameLiving hurt = bot;
            if (bot.Group != null)
            {
                foreach (GameLiving member in bot.Group.GetMembersInTheGroup())
                {
                    if (member.IsAlive && member.HealthPercent < hurt.HealthPercent &&
                        bot.IsWithinRadius(member, spell.Range > 0 ? spell.Range : Math.Max(spell.Radius, 1)))
                        hurt = member;
                }
            }
            return hurt.HealthPercent < HurtPercent ? hurt : null;
        }

        private static GameLiving EnemyTarget(GameBot bot, Spell spell)
        {
            if (bot.TargetObject is not GameLiving { IsAlive: true } enemy ||
                !GameServer.ServerRules.IsAllowedToAttack(bot, enemy, true) ||
                (bot.Brain as BotBrain)?.CanSeeStealthed(enemy) == false)
                return null;
            int reach = spell.Range > 0 ? spell.Range : spell.Radius;
            if (!bot.IsWithinRadius(enemy, reach))
                return null;
            // A shout or burst around the companion is cast on the companion itself.
            return spell.Range > 0 ? enemy : bot;
        }
    }
}
