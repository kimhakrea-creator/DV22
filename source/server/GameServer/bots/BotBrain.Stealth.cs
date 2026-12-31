using System;
using DOL.GS;
using DOL.GS.RealmAbilities;

namespace DOL.AI.Brain
{
    public partial class BotBrain
    {
        /// <summary>
        /// Whether a bot can see this target. A hidden enemy player or bot is seen only within the same detection range a
        /// real player would have (GamePlayer.CanDetect): a bot that picked it up while visible loses it when it hides.
        /// </summary>
        private bool CanSeeStealthed(GameLiving target)
        {
            if (target is not IGamePlayer hidden || !target.IsStealthed ||
                !GameServer.ServerRules.IsAllowedToAttack(Body, target, true) ||
                target.Group != null && target.Group == Body.Group)
                return true;
            if (target.effectListComponent.ContainsEffectForEffectType(eEffect.Vanish))
                return false;
            if (Body.effectListComponent.ContainsEffectForEffectType(eEffect.TrueSight))
                return true;

            int stealth = Math.Min(50, target.GetModifiedSpecLevel(Specs.Stealth));
            int levelDiff = Math.Max(0, Body.Level - stealth);
            bool camouflage = target.effectListComponent.ContainsEffectForEffectType(eEffect.Camouflage);
            int range = Body.HasAbility(Abilities.DetectHidden) && !target.HasAbility(Abilities.DetectHidden) && !camouflage
                ? levelDiff * 50 + 250
                : levelDiff * 20 + 125;
            if (Body.HasAbilityType(typeof(AtlasOF_SeeHidden)) && hidden.CharacterClass?.IsAssassin != true && !camouflage)
                range = Math.Max(range, 2700 - 36 * stealth);
            range += Body.BaseBuffBonusCategory[eProperty.Skill_Stealth];
            range += ModernMasteryOfStealth.DetectionBonus(Body, target);
            return Body.IsWithinRadius(target, Math.Min(range, 1900));
        }

        /// <summary>Stops everything aimed at a target that has gone out of sight into stealth.</summary>
        private void DropHiddenTargets()
        {
            bool dropped = false;
            foreach (GameLiving held in AggroList.Keys)
                if (!CanSeeStealthed(held))
                    dropped |= AggroList.TryRemove(held, out _);

            if (Body.TargetObject is GameLiving target && !CanSeeStealthed(target))
            {
                Body.StopAttack();
                if (Body.IsCasting && Body.castingComponent?.SpellHandler?.Spell?.IsHarmful == true)
                    Body.StopCurrentSpellcast();
                Body.TargetObject = null;
                dropped = true;
            }

            if (Body.FollowTarget is GameLiving followed && !CanSeeStealthed(followed))
            {
                Body.StopFollowing();
                Body.StopMovingOnPath();
                Body.StopMoving();
                dropped = true;
            }

            if (!dropped)
                return;

            lock (((System.Collections.ICollection)OrderedAggroList).SyncRoot)
                OrderedAggroList.Clear();
            LastHighestThreatInAttackRange = null;
            Body.ControlledBrain?.Disengage();
            if (!HasAggro && FSM.GetCurrentState()?.StateType == eFSMStateType.AGGRO)
                FSM.SetCurrentState(eFSMStateType.IDLE);
        }
    }
}
