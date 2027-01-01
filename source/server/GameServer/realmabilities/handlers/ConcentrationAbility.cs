using System;
using System.Collections.Generic;
using DOL.Database;
using DOL.GS.Effects;
using DOL.GS.PacketHandler;
using DOL.GS.PlayerClass;
using DOL.GS.SkillHandler;
using DOL.Language;

namespace DOL.GS.RealmAbilities
{
	/// <summary>
	/// Concentration - refresh quickcast
	/// </summary>
	public class ConcentrationAbility : TimedRealmAbility
	{
		public ConcentrationAbility(DbAbility dba, int level) : base(dba, level) { }

        /// <summary>
        /// Action
        /// </summary>
        /// <param name="living"></param>
        public override void Execute(GameLiving living)
        {
            if (CheckPreconditions(living, DEAD | SITTING | MEZZED | STUNNED)) return;

            // The reuse timer is only spent when there was a Quickcast wait to clear.
            bool reset = living is GamePlayer player && ResetQuickcast(player);
            SendCasterSpellEffectAndCastMessage(living, 7006, reset);
            if (reset)
                DisableSkill(living);
        }

        private static bool ResetQuickcast(GamePlayer player)
        {
            // Necromancers use Facilitate Painworking in place of Quickcast.
            if (player.CharacterClass is ClassDisciple)
            {
                foreach (Skill skill in player.GetAllDisabledSkills())
                {
                    if (skill.Name != "Facilitate Painworking" || player.GetSkillDisabledDuration(skill) <= 0)
                        continue;

                    player.RemoveDisabledSkill(skill);
                    player.Out.SendDisableSkill([new Tuple<Skill, int>(skill, 0)]);
                    return true;
                }

                return false;
            }

            Ability quickcast = player.GetAbility(Abilities.Quickcast);
            if (quickcast == null)
                return false;

            // Quickcast waits on two things: the greyed-out skill and the tick of its last use.
            long lastUse = player.TempProperties.GetProperty<long>(GamePlayer.QUICK_CAST_CHANGE_TICK);
            bool waiting = player.GetSkillDisabledDuration(quickcast) > 0 ||
                (lastUse > 0 && player.CurrentRegion.Time - lastUse < QuickCastAbilityHandler.DISABLE_DURATION);
            if (!waiting)
                return false;

            player.TempProperties.SetProperty(GamePlayer.QUICK_CAST_CHANGE_TICK, 0L);
            player.RemoveDisabledSkill(quickcast);
            // 1 ms re-enables the icon in the client.
            player.Out.SendDisableSkill([new Tuple<Skill, int>(quickcast, 1)]);
            return true;
        }

        public override int GetReUseDelay(int level)
		{
			if(ServerProperties.Properties.USE_NEW_ACTIVES_RAS_SCALING)
			{
				switch (level)
				{
					case 1: return 900;
					case 2: return 540;
					case 3: return 180;
					case 4: return 90;
					case 5: return 30;
				}
			}
			else
			{
				switch (level)
				{
					case 1: return 15 * 60;
					case 2: return 3 * 60;
					case 3: return 30;
				}
			}

			return 0;
		}

		public override void AddEffectsInfo(IList<string> list)
		{
			/*
			//TODO Translate
			if(ServerProperties.Properties.USE_NEW_ACTIVES_RAS_SCALING)
			{
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info1"));
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info2"));
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info3"));
	            list.Add("");
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info4"));
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info5"));			}
			else
			{
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info1"));
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info2"));
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info3"));
	            list.Add("");
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info4"));
	            list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info5"));
			}*/
			
			list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info4"));
			list.Add(LanguageMgr.GetTranslation(ServerProperties.Properties.SERV_LANGUAGE, "ConcentrationAbility.AddEffectsInfo.Info5"));
		}
	}
}