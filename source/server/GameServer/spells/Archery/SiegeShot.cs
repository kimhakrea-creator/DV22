using DOL.GS.Keeps;
using DOL.GS.PacketHandler;

namespace DOL.GS.Spells
{
	/// <summary>
	/// The archer's shot against keep doors, walls and siege weapons: a bow shot like the other <see cref="Archery"/> shots (bow
	/// required, endurance, archery interrupt rules), not a magic bolt.
	/// </summary>
	[SpellHandler(eSpellType.SiegeArrow)]
	public class SiegeArrow : Archery
	{
		// The owner's values: doors and walls take a twentieth of the x30 this server used before; siege weapons, which
		// already take only a thirtieth of any hit (GameSiegeWeapon.ModifyAttack), keep the full x30.
		private const double StructureMultiplier = 30.0 / 20;
		private const int SiegeWeaponMultiplier = 30;

		public override bool CheckBeginCast(GameLiving selectedTarget)
		{
			if (selectedTarget is not (GameKeepComponent or GameKeepDoor or GameSiegeWeapon))
			{
				MessageToCaster("Your target must be a Keep Component or a siege weapon!", eChatType.CT_Spell);
				return false;
			}

			return base.CheckBeginCast(selectedTarget);
		}

		public override void FinishSpellCast(GameLiving target)
		{
			if (target is not (GameKeepComponent or GameKeepDoor or GameSiegeWeapon))
			{
				MessageToCaster("Your target must be a Keep Component or a siege weapon!", eChatType.CT_SpellResisted);
				return;
			}

			base.FinishSpellCast(target);
		}

		// The arrow flies and lands here, not through ArrowOnTargetAction: that path runs a door's damage reduction a
		// second time on top of the one CalculateDamageToTarget already did.
		public override bool StartSpell(GameLiving target)
		{
			int flightMilliseconds = Caster.GetDistanceTo(target) * 1000 / 850;

			foreach (GamePlayer player in target.GetPlayersInRadius(WorldMgr.VISIBILITY_DISTANCE))
				player.Out.SendSpellEffectAnimation(Caster, target, Spell.ClientEffect, (ushort) (1 + flightMilliseconds / 100), false, 1);

			new ECSGameTimer(Caster, _ =>
			{
				Land(target);
				return 0;
			}, flightMilliseconds);
			return true;
		}

		private void Land(GameLiving target)
		{
			if (!target.IsAlive || target.ObjectState != GameObject.eObjectState.Active || target.CurrentRegionID != Caster.CurrentRegionID)
				return;

			AttackData ad = CalculateDamageToTarget(target);
			SendDamageMessages(ad);
			DamageTarget(ad, false, 0x14);
		}

		// The whole shot is this one calculation (Archery's own would count only the magical half).
		protected override double CalculateDamageEffectiveness()
		{
			return CasterEffectiveness;
		}

		public override AttackData CalculateDamageToTarget(GameLiving target)
		{
			AttackData ad = base.CalculateDamageToTarget(target);
			if (target is GameSiegeWeapon)
			{
				ad.Damage *= SiegeWeaponMultiplier;
				return ad;
			}

			if (ad.Damage > 0)
				ad.Damage = System.Math.Max(1, (int) (ad.Damage * StructureMultiplier));

			// Critical damage was never multiplied, so it shrinks by the twentieth alone; a critical stays at least 1.
			if (ad.CriticalDamage > 0)
				ad.CriticalDamage = System.Math.Max(1, ad.CriticalDamage / 20);
			return ad;
		}

		public override double CalculateToHitChance(GameLiving target)
		{
			return target is GameKeepComponent or GameKeepDoor or GameSiegeWeapon ? 100 : 0;
		}

		public SiegeArrow(GameLiving caster, Spell spell, SpellLine line) : base(caster, spell, line)
		{
			m_startReuseTimer = false; // Owner's choice: no reuse wait, whatever the spell row says.
		}
	}
}
