using System;
using DOL.AI.Brain;

namespace DOL.GS.Spells
{
    [SpellHandler(eSpellType.Taunt)]
    public class TauntSpellHandler : SpellHandler
    {
        private const int TauntingShoutSpellID = 14377;
        private const ushort ShoutClientEffect = 12529;

        public override string ShortDescription => $"Taunts the target, increasing your threat against it by {Spell.Value}.";

        public TauntSpellHandler(GameLiving caster, Spell spell, SpellLine spellLine) : base(caster, spell, spellLine) { }

        public override void FinishSpellCast(GameLiving target)
        {
            Caster.Mana -= PowerCost(target);

            // The tank shout's own effect number (its spell ID) has no art in the client, so the
            // shouter shows Valhalla's Rage's effect, whether or not anything stands in the cone.
            if (Spell.ID == TauntingShoutSpellID)
                SendEffectAnimation(Caster, ShoutClientEffect, 0, false, 1);

            base.FinishSpellCast(target);
        }

        public override void OnDirectEffect(GameLiving target)
        {
            if (target == null || !target.IsAlive || target.ObjectState is not GameObject.eObjectState.Active)
                return;

            if (Spell.ID == TauntingShoutSpellID)
                SendEffectAnimation(target, ShoutClientEffect, 0, false, 1);
            else
                SendEffectAnimation(target, 0, false, 1);

            AttackData ad = CalculateDamageToTarget(target);
            DamageTarget(ad, false);

            // No idea what spells the cone exclusion affects.
            if (Spell.Target is not eSpellTarget.CONE)
                target.StartInterruptTimer(target.SpellInterruptDuration, ad.AttackType, Caster);
        }

        protected override void OnSpellNegated(GameLiving target, SpellNegatedReason reason)
        {
            base.OnSpellNegated(target, reason);

            // No idea what spells the cone exclusion affects.
            if (Spell.Target is not eSpellTarget.CONE)
                target.StartInterruptTimer(target.SpellInterruptDuration, AttackData.eAttackType.Spell, Caster);
        }

        public override void DamageTarget(AttackData ad, bool showEffectAnimation, int attackResult)
        {
            base.DamageTarget(ad, showEffectAnimation, attackResult);

            // The taunt amount is a wild guess.
            if (Spell.Value > 0 && ad.Target is GameNPC npc && npc.Brain is IOldAggressiveBrain brain)
                brain.AddToAggroList(Caster, Math.Max(1, (int) (Spell.Value * Caster.Level * 0.1)));

            m_lastAttackData = ad;
        }
    }
}
